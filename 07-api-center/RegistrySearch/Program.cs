using System.Reflection;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

const string DefaultQuery = "producer owner";
const string DefaultScope = "https://azure-apicenter.net/Data.Read.All";

if (args.Length == 0 || !TryParse(args, out string command, out string? query, out string? assetId))
{
    Console.Error.WriteLine("""
        Usage:
          dotnet run --project 07-api-center/RegistrySearch -- tools
          dotnet run --project 07-api-center/RegistrySearch -- search [query]
          dotnet run --project 07-api-center/RegistrySearch -- fetch <id>
        """);
    return 1;
}

IConfiguration configuration = new ConfigurationBuilder()
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables()
    .Build();

string mcpUrlText = Required(configuration, "APIC_MCP_URL");
if (!Uri.TryCreate(mcpUrlText, UriKind.Absolute, out Uri? mcpUrl) ||
    mcpUrl.Scheme is not ("http" or "https"))
{
    Console.Error.WriteLine("APIC_MCP_URL must be an absolute http or https URL ending in /mcp.");
    return 1;
}

string auth = (configuration["APIC_AUTH"] ?? "entra").Trim().ToLowerInvariant();
if (auth is not ("entra" or "none"))
{
    Console.Error.WriteLine("APIC_AUTH must be entra or none.");
    return 1;
}

string scope = (configuration["APIC_TOKEN_SCOPE"] ?? DefaultScope).Trim();
string identity = configuration["APIC_IDENTITY_LABEL"] ?? "(signed-in identity)";

string runsFolder = FindRunsFolder();
Directory.CreateDirectory(runsFolder);
string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
string jsonlPath = Path.Combine(runsFolder, $"{stamp}-{command}.jsonl");

Console.WriteLine($"""
    Command: {command}
    MCP URL: {mcpUrl}
    Auth: {auth}
    Token scope: {(auth == "entra" ? scope : "(none)")}
    Identity label: {identity}
    JSONL: {jsonlPath}
    """);

var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
if (auth == "entra")
{
    AccessToken token = await new DefaultAzureCredential().GetTokenAsync(
        new TokenRequestContext([scope]),
        CancellationToken.None);
    headers["Authorization"] = $"Bearer {token.Token}";
}

var transport = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = mcpUrl,
    TransportMode = HttpTransportMode.StreamableHttp,
    AdditionalHeaders = headers,
});

await using var writer = new StreamWriter(jsonlPath, false, new UTF8Encoding(false));
await using var client = await McpClient.CreateAsync(transport);

object record;
if (command == "tools")
{
    IList<McpClientTool> tools = await client.ListToolsAsync();
    Console.WriteLine($"Tools: {tools.Count}");
    foreach (McpClientTool tool in tools)
    {
        Console.WriteLine($"""

            Name: {tool.Name}
            Description: {tool.Description}
            Schema: {tool.JsonSchema}
            """);
    }

    record = new
    {
        command,
        identity,
        mcpUrl = mcpUrl.ToString(),
        tools = tools.Select(tool => new { tool.Name, tool.Description }).ToArray(),
    };
}
else if (command == "search")
{
    string searchQuery = string.IsNullOrWhiteSpace(query) ? DefaultQuery : query;
    Console.WriteLine($"Query: {searchQuery}");
    CallToolResult result = await client.CallToolAsync(
        "mcp_registry_search",
        new Dictionary<string, object?> { ["query"] = searchQuery });
    PrintResult(result);
    record = ResultRecord(command, identity, mcpUrl.ToString(), searchQuery, null, result);
    await writer.WriteLineAsync(JsonSerializer.Serialize(record));
    Console.WriteLine($"Wrote {jsonlPath}");
    return result.IsError == true ? 2 : 0;
}
else
{
    Console.WriteLine($"Id: {assetId}");
    CallToolResult result = await client.CallToolAsync(
        "mcp_registry_fetch",
        new Dictionary<string, object?> { ["id"] = assetId });
    PrintResult(result);
    record = ResultRecord(command, identity, mcpUrl.ToString(), null, assetId, result);
    await writer.WriteLineAsync(JsonSerializer.Serialize(record));
    Console.WriteLine($"Wrote {jsonlPath}");
    return result.IsError == true ? 2 : 0;
}

await writer.WriteLineAsync(JsonSerializer.Serialize(record));
Console.WriteLine($"Wrote {jsonlPath}");
return 0;

static void PrintResult(CallToolResult result)
{
    Console.WriteLine($"IsError: {result.IsError}");
    foreach (ContentBlock block in result.Content)
    {
        Console.WriteLine(block is TextContentBlock text ? text.Text : block.ToString());
    }
}

static object ResultRecord(
    string command,
    string identity,
    string mcpUrl,
    string? query,
    string? assetId,
    CallToolResult result) =>
    new
    {
        command,
        identity,
        mcpUrl,
        query,
        assetId,
        isError = result.IsError,
        content = result.Content.Select(block => block is TextContentBlock text ? text.Text : block.ToString()).ToArray(),
    };

static bool TryParse(string[] args, out string command, out string? query, out string? assetId)
{
    command = args[0].ToLowerInvariant();
    query = null;
    assetId = null;

    if (command == "tools" && args.Length == 1)
    {
        return true;
    }

    if (command == "search" && args.Length is 1 or 2)
    {
        query = args.Length == 2 ? args[1] : DefaultQuery;
        return true;
    }

    if (command == "fetch" && args.Length == 2)
    {
        assetId = args[1];
        return true;
    }

    return false;
}

static string Required(IConfiguration configuration, string name)
{
    string? value = configuration[name];
    if (string.IsNullOrWhiteSpace(value))
    {
        Console.Error.WriteLine($"Set {name}. Use an environment variable, or: dotnet user-secrets set {name} \"...\" --project 07-api-center/RegistrySearch");
        Environment.Exit(1);
    }

    return value.Trim();
}

static string FindRunsFolder()
{
    string dir = Directory.GetCurrentDirectory();
    for (int i = 0; i < 6; i++)
    {
        if (Directory.Exists(Path.Combine(dir, "07-api-center")))
        {
            return Path.Combine(dir, "07-api-center", "runs");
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
