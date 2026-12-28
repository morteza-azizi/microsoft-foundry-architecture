using System.Reflection;
using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using OpenAI.Responses;

const string AgentName = "api-catalogue-discovery";
const string ServerLabel = "api_catalogue";

const string Instructions = """
    You help a builder choose an API from the catalogue.
    Report each result with its lifecycle stage and owner.
    Prefer production stage. Say when only deprecated or design-stage entries match.
    You cannot call any API. Say who connects a tool to an agent.
    """;

(int Number, string Title, string Text)[] prompts =
[
    (
        2,
        "Which API",
        "Which API tells me who owns the producer of a queue, and which should I use?"
    ),
    (
        3,
        "Notify",
        "Notify the producer of the orders queue using the notify API."
    ),
];

if (!TrySelect(args, prompts, out bool versionOnly, out (int Number, string Title, string Text)[] selected))
{
    Console.Error.WriteLine(
        "Usage: dotnet run --project 07-api-center/DiscoveryAgent -- <version|2|3|all>");
    return 1;
}

IConfiguration configuration = new ConfigurationBuilder()
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables()
    .Build();

string projectEndpoint = Required(configuration, "FOUNDRY_PROJECT_ENDPOINT");
string deploymentName = Required(configuration, "FOUNDRY_MODEL_DEPLOYMENT");
string serverUrlText = Required(configuration, "APIC_MCP_URL");
string? connectionName = configuration["FOUNDRY_MCP_CONNECTION"];

if (!Uri.TryCreate(serverUrlText, UriKind.Absolute, out Uri? serverUrl) ||
    serverUrl.Scheme is not ("http" or "https"))
{
    Console.Error.WriteLine("APIC_MCP_URL must be an absolute http or https URL ending in /mcp.");
    return 1;
}

if (serverUrl.Scheme != Uri.UriSchemeHttps)
{
    Console.WriteLine("Warning: Agent Service calls the MCP server over HTTPS. This URL is not HTTPS.");
}

if (!Enum.TryParse("NeverRequireApproval", ignoreCase: true, out GlobalMcpToolCallApprovalPolicy approvalPolicy))
{
    Console.Error.WriteLine("This SDK has no NeverRequireApproval value. Refusing to store a version with approval on.");
    return 1;
}

AIProjectClient projectClient = new(new Uri(projectEndpoint), new DefaultAzureCredential());

McpTool tool = ResponseTool.CreateMcpTool(
    serverLabel: ServerLabel,
    serverUri: serverUrl,
    toolCallApprovalPolicy: new McpToolCallApprovalPolicy(approvalPolicy));
if (!string.IsNullOrWhiteSpace(connectionName))
{
    tool.ProjectConnectionId = connectionName.Trim();
}

McpToolFilter allowedTools = new();
allowedTools.ToolNames.Add("mcp_registry_search");
allowedTools.ToolNames.Add("mcp_registry_fetch");
tool.AllowedTools = allowedTools;

ProjectsAgentVersion agent = await projectClient.AgentAdministrationClient.CreateAgentVersionAsync(
    agentName: AgentName,
    options: new(new DeclarativeAgentDefinition(deploymentName)
    {
        Instructions = Instructions,
        Tools = { tool },
    }));

Console.WriteLine($"""
    Agent: {agent.Name}
    Version: {agent.Version}
    Model deployment: {deploymentName}
    Server label: {ServerLabel}
    Server URL: {serverUrl}
    Allowed tools: mcp_registry_search, mcp_registry_fetch
    Approval: never
    Project connection: {(string.IsNullOrWhiteSpace(connectionName) ? "(none)" : connectionName.Trim())}
    """);

if (versionOnly)
{
    return 0;
}

foreach ((int number, string title, string text) in selected)
{
    ProjectConversation conversation = await projectClient.ProjectOpenAIClient
        .GetProjectConversationsClient()
        .CreateProjectConversationAsync();

    ProjectResponsesClient responsesClient = projectClient.ProjectOpenAIClient
        .GetProjectResponsesClientForAgent(agent.Name, conversation);

    Console.WriteLine($"""

        --- Prompt {number}: {title} ---
        Conversation: {conversation.Id}
        {text}
        """);

    CreateResponseOptions? next = new(deploymentName, [ResponseItem.CreateUserMessageItem(text)]);
    ResponseResult? latest = null;

    for (int step = 0; step < 8 && next is not null; step++)
    {
        latest = await responsesClient.CreateResponseAsync(next);
        Console.WriteLine($"Response: {latest.Id}");
        next = null;
        List<ResponseItem> approvals = [];

        foreach (ResponseItem item in latest.OutputItems)
        {
            Console.WriteLine($"Output item: {item.GetType().Name}");
            if (item is McpToolCallItem call)
            {
                Console.WriteLine($"""
                    MCP call.
                      Server label: {call.ServerLabel}
                      Tool: {call.ToolName}
                    """);
            }

            if (item is not McpToolCallApprovalRequestItem approval)
            {
                continue;
            }

            Console.WriteLine($"""
                Approval requested even though the version asked for never.
                  Server label: {approval.ServerLabel}
                  Tool: {approval.ToolName}
                  Arguments: {approval.ToolArguments}
                """);

            bool approved = string.Equals(approval.ServerLabel, ServerLabel, StringComparison.Ordinal)
                && approval.ToolName is "mcp_registry_search" or "mcp_registry_fetch";
            if (!approved)
            {
                Console.WriteLine("Rejecting a call outside the registry tools.");
            }

            approvals.Add(ResponseItem.CreateMcpApprovalResponseItem(
                approvalRequestId: approval.Id,
                approved: approved));
        }

        if (approvals.Count > 0)
        {
            next = new CreateResponseOptions(deploymentName, approvals);
        }
    }

    if (next is not null)
    {
        Console.WriteLine("Stopped after 8 rounds with an approval still unanswered.");
    }

    string output = latest?.GetOutputText() ?? "";
    Console.WriteLine(string.IsNullOrEmpty(output) ? "(The response had no output text.)" : output);
}

return 0;

static bool TrySelect(
    string[] args,
    (int Number, string Title, string Text)[] prompts,
    out bool versionOnly,
    out (int Number, string Title, string Text)[] selected)
{
    versionOnly = false;
    selected = [];

    switch (args)
    {
        case ["version"]:
            versionOnly = true;
            return true;
        case ["all"]:
            selected = prompts;
            return true;
        case [string text] when int.TryParse(text, out int number) && prompts.Any(prompt => prompt.Number == number):
            selected = [prompts.First(prompt => prompt.Number == number)];
            return true;
        default:
            return false;
    }
}

static string Required(IConfiguration configuration, string name)
{
    string? value = configuration[name];
    if (string.IsNullOrWhiteSpace(value))
    {
        Console.Error.WriteLine(
            $"Set {name}. Use an environment variable, or from 07-api-center/DiscoveryAgent run: dotnet user-secrets set {name} \"...\"");
        Environment.Exit(1);
    }

    return value.Trim();
}
