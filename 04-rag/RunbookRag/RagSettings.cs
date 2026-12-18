using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace RunbookRag;

/// <summary>
/// All settings in one place. Values come from user secrets, then environment variables, as in the other parts.
/// Both console programs share one UserSecretsId, so one `dotnet user-secrets set` serves both.
/// </summary>
public sealed class RagSettings
{
    public string CorpusPath { get; set; } = "";
    public string RunsPath { get; set; } = "";
    public SearchSettings Search { get; set; } = new();
    public OpenAISettings OpenAI { get; set; } = new();
    public FoundrySettings Foundry { get; set; } = new();

    public static RagSettings Load(bool needFoundry = false)
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddUserSecrets(Assembly.GetEntryAssembly()!, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var partFolder = FindPartFolder();
        var s = new RagSettings
        {
            CorpusPath = Path.Combine(partFolder, "corpus"),
            RunsPath = Path.Combine(partFolder, "runs"),
            Search = new SearchSettings
            {
                Endpoint = Required(config, "SEARCH_ENDPOINT"),
                ApiKey = Optional(config, "SEARCH_API_KEY"),
                UseSemanticRanker = !string.Equals(Optional(config, "SEARCH_SEMANTIC_RANKER"), "false", StringComparison.OrdinalIgnoreCase)
            },
            OpenAI = new OpenAISettings
            {
                Endpoint = Required(config, "AZURE_OPENAI_ENDPOINT"),
                ApiKey = Optional(config, "AZURE_OPENAI_API_KEY"),
                ChatDeployment = Required(config, "FOUNDRY_MODEL_DEPLOYMENT"),
                EmbeddingDeployment = Optional(config, "AZURE_OPENAI_EMBEDDING_DEPLOYMENT") ?? "text-embedding-3-small",
                EmbeddingModel = Optional(config, "AZURE_OPENAI_EMBEDDING_MODEL") ?? "text-embedding-3-small"
            }
        };

        if (needFoundry)
        {
            s.Foundry = new FoundrySettings
            {
                ProjectEndpoint = Required(config, "FOUNDRY_PROJECT_ENDPOINT"),
                SearchConnectionName = Required(config, "FOUNDRY_SEARCH_CONNECTION"),
                AgentModel = s.OpenAI.ChatDeployment,
                AgentName = Optional(config, "FOUNDRY_AGENT_NAME") ?? "failed-message-advisor"
            };
        }

        return s;
    }

    /// <summary>Finds 04-rag from the repository root, from 04-rag itself, or from a project folder.</summary>
    private static string FindPartFolder()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "corpus"))) return dir.FullName;
            var part = Path.Combine(dir.FullName, "04-rag");
            if (Directory.Exists(Path.Combine(part, "corpus"))) return part;
        }
        throw new InvalidOperationException("04-rag/corpus not found. Run from the repository root.");
    }

    private static string? Optional(IConfiguration config, string name) =>
        string.IsNullOrWhiteSpace(config[name]) ? null : config[name]!.Trim();

    private static string Required(IConfiguration config, string name)
    {
        var value = Optional(config, name);
        if (value is null)
        {
            Console.Error.WriteLine(
                $"Set {name}. Use an environment variable, or from 04-rag/RagByHand run: dotnet user-secrets set {name} \"...\"");
            Environment.Exit(1);
        }
        return value;
    }
}

public sealed class SearchSettings
{
    /// <summary>https://&lt;name&gt;.search.windows.net</summary>
    public string Endpoint { get; set; } = "";
    /// <summary>Optional. Admin key. Empty: your Entra identity (az login).</summary>
    public string? ApiKey { get; set; }
    public string CurrentIndex { get; set; } = "runbooks-current";
    public string AllIndex { get; set; } = "runbooks-all";
    /// <summary>The semantic ranker needs the Basic tier or higher.</summary>
    public bool UseSemanticRanker { get; set; } = true;
    public int TopK { get; set; } = 5;
}

public sealed class OpenAISettings
{
    /// <summary>The Azure OpenAI endpoint of the Foundry resource: https://&lt;resource&gt;.openai.azure.com/</summary>
    public string Endpoint { get; set; } = "";
    /// <summary>Optional. Empty: your Entra identity (az login).</summary>
    public string? ApiKey { get; set; }
    public string ChatDeployment { get; set; } = "";
    public string EmbeddingDeployment { get; set; } = "text-embedding-3-small";
    /// <summary>Model name of the embedding deployment. The index vectorizer needs it.</summary>
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
    public int EmbeddingDimensions { get; set; } = 1536;
}

public sealed class FoundrySettings
{
    /// <summary>https://&lt;resource&gt;.services.ai.azure.com/api/projects/&lt;project&gt;</summary>
    public string ProjectEndpoint { get; set; } = "";
    /// <summary>Name of the Azure AI Search connection in the Foundry project.</summary>
    public string SearchConnectionName { get; set; } = "";
    public string AgentModel { get; set; } = "";
    public string AgentName { get; set; } = "failed-message-advisor";
}
