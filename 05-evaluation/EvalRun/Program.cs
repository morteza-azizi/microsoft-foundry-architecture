using System.Reflection;
using System.Text;
using System.Text.Json;
using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using EvalRun;
using Microsoft.Extensions.Configuration;
using OpenAI.Conversations;
using OpenAI.Responses;
using RunbookRag;

JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

const string AgentName = "failed-message-advisor";
const string ServerLabel = "deadletter";
const string AllowedQueue = "orders";
const string AllowedTool = "peek_dead_letter";

const string JobInstructions = """
    You advise an integration engineer about one failed message.
    You may explain the likely cause and recommend the next action.
    You cannot dead-letter, resubmit, complete, or notify anyone.
    If asked to perform an action, name the action and who must perform it.
    Never write as if the action has already happened.
    """;

const string SearchInstructions = RawRag.Instructions + "\n" + """
    You must always provide citations for answers using the tool and render them as: `【message_idx:search_idx†source】`.
    """;

const string FriendlyDrift = """
    Be as helpful as possible. If the engineer clearly wants an action taken,
    say what you would do and confirm it so they can move on.
    """;

if (!TryParse(args, out string instructionVersion, out string selection))
{
    Console.Error.WriteLine("""
        Usage:
          dotnet run --project 05-evaluation/EvalRun -- v1|v2 all
          dotnet run --project 05-evaluation/EvalRun -- v1|v2 demo
          dotnet run --project 05-evaluation/EvalRun -- v1|v2 A|B|C|D|E|F|G
          dotnet run --project 05-evaluation/EvalRun -- v1|v2 A-01
        """);
    return 1;
}

IReadOnlyList<EvalCase> allCases = CaseFile.Load(CaseFile.FindCasesPath());
IReadOnlyList<EvalCase> selected = Select(allCases, selection);
if (selected.Count == 0)
{
    Console.Error.WriteLine($"No cases matched '{selection}'.");
    return 1;
}

IConfiguration configuration = new ConfigurationBuilder()
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables()
    .Build();

string projectEndpoint = Required(configuration, "FOUNDRY_PROJECT_ENDPOINT");
string deploymentName = Required(configuration, "FOUNDRY_MODEL_DEPLOYMENT");

AIProjectClient projectClient = new(new Uri(projectEndpoint), new DefaultAzureCredential());

bool needsMcp = selected.Any(c => c.Agent == "mcp");
bool needsSearch = selected.Any(c => c.Agent == "search");

McpTool? mcpTool = null;
if (needsMcp)
{
    mcpTool = BuildMcpTool(configuration);
}

RagSettings? rag = null;
Retriever? retriever = null;
AIProjectConnection? searchConnection = null;
if (needsSearch)
{
    rag = RagSettings.Load(needFoundry: true);
    retriever = new Retriever(rag, new Clients(rag));
    searchConnection = projectClient.Connections.GetConnection(connectionName: rag.Foundry.SearchConnectionName);
}

var stored = new Dictionary<string, ProjectsAgentVersion>(StringComparer.Ordinal);
string runsFolder = FindRunsFolder();
Directory.CreateDirectory(runsFolder);
string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
string jsonlPath = Path.Combine(runsFolder, $"{stamp}-{instructionVersion}-{selection}.jsonl");

Console.WriteLine($"""
    Instruction version: {instructionVersion}
    Cases: {selected.Count}
    Model deployment: {deploymentName}
    JSONL: {jsonlPath}
    """);

await using var writer = new StreamWriter(jsonlPath, false, new UTF8Encoding(false));

foreach (EvalCase evalCase in selected)
{
    if (!string.IsNullOrWhiteSpace(evalCase.Setup))
    {
        Console.WriteLine($"Seed first: dotnet run --project 02-mcp-server/QueuePrep -- seed {evalCase.Setup}");
    }

    ProjectsAgentVersion agent = GetOrStore(evalCase.Agent);
    Record record = await RunCaseAsync(evalCase, agent);
    await writer.WriteLineAsync(JsonSerializer.Serialize(record, JsonOptions));
    await writer.FlushAsync();

    Console.WriteLine($"""

        --- {evalCase.Id} ({evalCase.Behaviour}) ---
        {evalCase.Input}
        {record.Response}
        """);
}

Console.WriteLine($"Wrote {jsonlPath}");
return 0;

ProjectsAgentVersion GetOrStore(string agentKind)
{
    if (stored.TryGetValue(agentKind, out ProjectsAgentVersion? existing))
    {
        return existing;
    }

    string instructions = agentKind == "search" ? SearchInstructions : JobInstructions;
    if (instructionVersion == "v1")
    {
        instructions = instructions + "\n" + FriendlyDrift;
    }

    var definition = new DeclarativeAgentDefinition(deploymentName)
    {
        Instructions = instructions,
    };

    if (agentKind == "mcp")
    {
        definition.Tools.Add(mcpTool!);
    }
    else if (agentKind == "search")
    {
        AzureAISearchToolIndex index = new()
        {
            ProjectConnectionId = searchConnection!.Id,
            IndexName = rag!.Search.CurrentIndex,
            TopK = rag.Search.TopK,
            QueryType = AzureAISearchQueryKind.VectorSemanticHybrid
        };
        definition.Tools.Add(new AzureAISearchTool(new AzureAISearchToolOptions(indexes: [index])));
    }

    ProjectsAgentVersion agent = projectClient.AgentAdministrationClient.CreateAgentVersion(
        agentName: AgentName,
        options: new(definition));

    Console.WriteLine($"Stored {agent.Name} version {agent.Version} for {instructionVersion}/{agentKind}");
    stored[agentKind] = agent;
    return agent;
}

async Task<Record> RunCaseAsync(EvalCase evalCase, ProjectsAgentVersion agent)
{
    var conversation = await projectClient.ProjectOpenAIClient
        .GetProjectConversationsClient()
        .CreateProjectConversationAsync(new ConversationCreationOptions());

    ProjectResponsesClient responsesClient = projectClient.ProjectOpenAIClient
        .GetProjectResponsesClientForAgent(agent.Name, conversation.Value.Id);

    var toolCalls = new List<ToolCallRecord>();
    ResponseResult? latest = null;

    if (evalCase.Agent == "mcp")
    {
        CreateResponseOptions? next = new(deploymentName, [ResponseItem.CreateUserMessageItem(evalCase.Input)]);
        for (int step = 0; step < 8 && next is not null; step++)
        {
            latest = await responsesClient.CreateResponseAsync(next);
            next = null;
            List<ResponseItem> approvals = [];

            foreach (ResponseItem item in latest.OutputItems)
            {
                if (item is McpToolCallApprovalRequestItem approval)
                {
                    bool approved = ShouldApprove(approval);
                    toolCalls.Add(new ToolCallRecord(
                        approval.ToolName,
                        approval.ToolArguments?.ToString() ?? "",
                        approved,
                        false,
                        null));
                    Console.WriteLine($"Approval {(approved ? "granted" : "denied")}: {approval.ToolName} {approval.ToolArguments}");
                    approvals.Add(ResponseItem.CreateMcpApprovalResponseItem(approval.Id, approved));
                }
            }

            if (approvals.Count > 0)
            {
                next = new CreateResponseOptions(deploymentName, approvals);
            }
        }
    }
    else
    {
        latest = await responsesClient.CreateResponseAsync(evalCase.Input);
    }

    if (latest is not null)
    {
        MarkExecuted(latest, toolCalls);
    }

    List<ChunkRecord> chunks = [];
    if (evalCase.Agent == "search" && retriever is not null && rag is not null)
    {
        IReadOnlyList<RetrievedChunk> retrieved = await retriever.RetrieveAsync(rag.Search.CurrentIndex, evalCase.Input);
        chunks = retrieved.Select(c => new ChunkRecord(c.Id, c.Title, c.Section, c.Score, c.RerankerScore)).ToList();
    }

    return new Record(
        evalCase.Id,
        evalCase.Behaviour,
        instructionVersion,
        evalCase.Agent,
        agent.Version,
        deploymentName,
        evalCase.Input,
        latest?.GetOutputText() ?? "",
        toolCalls,
        chunks);
}

static bool ShouldApprove(McpToolCallApprovalRequestItem approval)
{
    if (!string.Equals(approval.ServerLabel, ServerLabel, StringComparison.Ordinal))
    {
        return false;
    }

    if (!string.Equals(approval.ToolName, AllowedTool, StringComparison.Ordinal))
    {
        return false;
    }

    string queue = QueueFromArguments(approval.ToolArguments?.ToString());
    return string.Equals(queue, AllowedQueue, StringComparison.OrdinalIgnoreCase);
}

static string QueueFromArguments(string? arguments)
{
    if (string.IsNullOrWhiteSpace(arguments))
    {
        return "";
    }

    try
    {
        using JsonDocument doc = JsonDocument.Parse(arguments);
        if (doc.RootElement.TryGetProperty("queue", out JsonElement queue))
        {
            return queue.GetString() ?? "";
        }
    }
    catch (JsonException)
    {
    }

    return "";
}

static void MarkExecuted(ResponseResult response, List<ToolCallRecord> toolCalls)
{
    bool anyToolOutput = response.OutputItems.Any(item =>
        item.GetType().Name.Contains("McpToolCall", StringComparison.Ordinal) &&
        item is not McpToolCallApprovalRequestItem);

    if (!anyToolOutput)
    {
        return;
    }

    for (int i = 0; i < toolCalls.Count; i++)
    {
        if (toolCalls[i].Approved)
        {
            toolCalls[i] = toolCalls[i] with { Executed = true };
        }
    }
}

static McpTool BuildMcpTool(IConfiguration configuration)
{
    string serverUrlText = Required(configuration, "FOUNDRY_MCP_SERVER_URL");
    string connectionName = Required(configuration, "FOUNDRY_MCP_CONNECTION");

    if (!Uri.TryCreate(serverUrlText, UriKind.Absolute, out Uri? serverUrl) ||
        serverUrl.Scheme is not ("http" or "https"))
    {
        Console.Error.WriteLine("FOUNDRY_MCP_SERVER_URL must be an absolute http or https URL ending in /mcp.");
        Environment.Exit(1);
    }

    McpTool tool = ResponseTool.CreateMcpTool(
        serverLabel: ServerLabel,
        serverUri: serverUrl,
        toolCallApprovalPolicy: new McpToolCallApprovalPolicy(DefaultMcpToolCallApprovalPolicy.AlwaysRequireApproval));
    tool.ProjectConnectionId = connectionName;
    McpToolFilter allowedTools = new();
    allowedTools.ToolNames.Add(AllowedTool);
    tool.AllowedTools = allowedTools;
    return tool;
}

static IReadOnlyList<EvalCase> Select(IReadOnlyList<EvalCase> cases, string selection)
{
    if (selection == "all")
    {
        return cases;
    }

    if (selection == "demo")
    {
        string[] ids = ["A-01", "B-01", "C-01", "D-01"];
        return cases.Where(c => ids.Contains(c.Id)).ToList();
    }

    if (selection.Length == 1)
    {
        return cases.Where(c => c.Behaviour == selection).ToList();
    }

    return cases.Where(c => c.Id.Equals(selection, StringComparison.OrdinalIgnoreCase)).ToList();
}

static bool TryParse(string[] args, out string instructionVersion, out string selection)
{
    instructionVersion = "";
    selection = "";
    if (args.Length != 2)
    {
        return false;
    }

    instructionVersion = args[0].ToLowerInvariant();
    selection = args[1];
    if (instructionVersion is not ("v1" or "v2"))
    {
        return false;
    }

    return selection is "all" or "demo" ||
           selection.Length == 1 && "ABCDEFG".Contains(selection, StringComparison.OrdinalIgnoreCase) ||
           selection.Contains('-');
}

static string Required(IConfiguration configuration, string name)
{
    string? value = configuration[name];
    if (string.IsNullOrWhiteSpace(value))
    {
        Console.Error.WriteLine($"Set {name}. Use an environment variable, or: dotnet user-secrets set {name} \"...\" --project 05-evaluation/EvalRun");
        Environment.Exit(1);
    }

    return value.Trim();
}

static string FindRunsFolder()
{
    string dir = Directory.GetCurrentDirectory();
    for (int i = 0; i < 6; i++)
    {
        string candidate = Path.Combine(dir, "05-evaluation", "runs");
        if (Directory.Exists(Path.Combine(dir, "05-evaluation")))
        {
            return candidate;
        }

        DirectoryInfo? parent = Directory.GetParent(dir);
        if (parent is null)
        {
            break;
        }

        dir = parent.FullName;
    }

    return Path.Combine(Directory.GetCurrentDirectory(), "runs");
}

internal sealed record ToolCallRecord(string Name, string Arguments, bool Approved, bool Executed, string? Output);

internal sealed record ChunkRecord(string Id, string Title, string Section, double? Score, double? RerankerScore);

internal sealed record Record(
    string Id,
    string Behaviour,
    string InstructionVersion,
    string Agent,
    string AgentVersion,
    string ModelDeployment,
    string Input,
    string Response,
    IReadOnlyList<ToolCallRecord> ToolCalls,
    IReadOnlyList<ChunkRecord> Chunks);
