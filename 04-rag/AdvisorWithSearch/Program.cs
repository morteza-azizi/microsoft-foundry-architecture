using System.Text;
using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using OpenAI.Responses;
using RunbookRag;

// The agent from Parts 1-3, now with the Azure AI Search tool.
// Retrieval and prompt building, which RagByHand does in its own code, are done by the platform.
//
//   dotnet run --project 04-rag/AdvisorWithSearch -- ask "<question>" [--all] [--filter "status eq 'current'"]
//   dotnet run --project 04-rag/AdvisorWithSearch -- cases
//
// Every question stores a new version of the agent first, so the version that answers is always the one with the right index.
// (A conversation by agent name uses the latest version.) Record the version numbers the run prints.

var settings = RagSettings.Load(needFoundry: true);

// The article's four lines, plus the citation format the Azure AI Search tool needs to return citations.
const string Instructions = RawRag.Instructions + "\n" + """
    You must always provide citations for answers using the tool and render them as: `【message_idx:search_idx†source】`.
    """;

// The run output does not show which chunks the tool retrieved. So, as the article says,
// we query the index with the same question and record that: a record of the search, not of what the agent was shown.
var clients = new Clients(settings);
var retriever = new Retriever(settings, clients);
const string IndexRecordLabel = "Index record: what the index returns for this question (not necessarily what the agent was shown)";

AIProjectClient project = new(new Uri(settings.Foundry.ProjectEndpoint), new DefaultAzureCredential());
AIProjectConnection searchConnection = project.Connections.GetConnection(connectionName: settings.Foundry.SearchConnectionName);
var versions = new List<(string Question, string Key, ProjectsAgentVersion Version)>();

var command = args.FirstOrDefault()?.ToLowerInvariant();
switch (command)
{
    case "ask":
    {
        var question = args.ElementAtOrDefault(1) ?? throw new ArgumentException("Usage: ask \"<question>\" [--all] [--filter \"...\"]");
        var index = args.Contains("--all") ? settings.Search.AllIndex : settings.Search.CurrentIndex;
        var filterAt = Array.IndexOf(args, "--filter");
        var filter = filterAt > 0 ? args.ElementAtOrDefault(filterAt + 1) : null;

        var answer = await AskAsync(index, question, filter);
        Report.PrintChunks(answer.Chunks);
        Report.PrintAnswer(answer.Answer);
        break;
    }

    case "cases":
    {
        var md = new StringBuilder($"# Cases, Foundry agent, {DateTime.Now:yyyy-MM-dd HH:mm}\n\n");
        md.AppendLine($"Agent: `{settings.Foundry.AgentName}`, model deployment: `{settings.Foundry.AgentModel}`, tool: Azure AI Search, query type: vector_semantic_hybrid, top {settings.Search.TopK}\n");
        foreach (var c in DemoCases.All)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"Case {c.Key}: {c.Name}");
            Console.ResetColor();
            Console.WriteLine($"Q: {c.Question}");
            var answer = await AskAsync(DemoCases.IndexFor(c, settings), c.Question, filter: null);
            Report.PrintChunks(answer.Chunks);
            Report.PrintAnswer(answer.Answer);
            md.Append(Report.ToMarkdown(c, answer, "Foundry agent", IndexRecordLabel));
        }
        md.AppendLine("## Agent versions\n");
        foreach (var (q, key, v) in versions) md.AppendLine($"- `{v.Name}` version `{v.Version}`: `{key}`, {q}");
        Console.WriteLine($"Saved: {Report.Save(settings, "agent-cases", md.ToString())}");
        break;
    }

    default:
        Console.WriteLine("Commands: ask \"<question>\" [--all] [--filter \"...\"] | cases");
        break;
}

ProjectsAgentVersion StoreVersion(string indexName, string? filter, string question)
{
    var key = filter is null ? indexName : $"{indexName} | {filter}";

    // 1. Point the tool at one index. The filter, if any, applies to every query the agent makes.
    AzureAISearchToolIndex index = new()
    {
        ProjectConnectionId = searchConnection.Id,
        IndexName = indexName,
        TopK = settings.Search.TopK,
        QueryType = AzureAISearchQueryKind.VectorSemanticHybrid
    };
    if (!string.IsNullOrWhiteSpace(filter)) index.Filter = filter;

    // 2. Store a version of the agent: model + instructions + one tool.
    DeclarativeAgentDefinition definition = new(model: settings.Foundry.AgentModel)
    {
        Instructions = Instructions,
        Tools = { new AzureAISearchTool(new AzureAISearchToolOptions(indexes: [index])) }
    };
    ProjectsAgentVersion agent = project.AgentAdministrationClient.CreateAgentVersion(
        agentName: settings.Foundry.AgentName,
        options: new(definition));

    Console.WriteLine($"Stored {agent.Name} version {agent.Version} for '{key}'");
    versions.Add((question, key, agent));
    return agent;
}

async Task<RagAnswer> AskAsync(string indexName, string question, string? filter)
{
    var agent = StoreVersion(indexName, filter, question);

    // 3. Ask. One question, one new conversation.
    ProjectResponsesClient responses = project.ProjectOpenAIClient.GetProjectResponsesClientForAgent(agent.Name);
    ResponseResult response = responses.CreateResponse(question);
    if (response.Status != ResponseStatus.Completed)
        throw new InvalidOperationException($"Response ended with status {response.Status}.");

    // 4. Show what came back: the output items (including the tool call) and the citations.
    Console.ForegroundColor = ConsoleColor.DarkGray;
    foreach (ResponseItem item in response.OutputItems)
    {
        Console.WriteLine($"  output item: {item.GetType().Name}");
        if (item is MessageResponseItem message)
            foreach (ResponseContentPart part in message.Content)
                foreach (ResponseMessageAnnotation annotation in part.OutputTextAnnotations)
                    if (annotation is UriCitationMessageAnnotation cite)
                        Console.WriteLine($"  citation: {cite.Title} → {cite.Uri}");
    }
    Console.ResetColor();

    // 5. The index record: same question, same index, same filter.
    var indexRecord = await retriever.RetrieveAsync(indexName, question, filter);

    return new RagAnswer(question, indexName, indexRecord, response.GetOutputText());
}
