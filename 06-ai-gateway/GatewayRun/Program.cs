using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;

JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

const string Prompt = "Reply with the single word pong.";
const int BurstCount = 40;
const int SummarizerIntervalSeconds = 10;
const int DefaultQuotaMaxCalls = 40;

if (args.Length == 0 || !TryParse(args, out string command, out string projectKey, out int quotaMax))
{
    Console.Error.WriteLine("""
        Usage:
          dotnet run --project 06-ai-gateway/GatewayRun -- one triage|summarizer
          dotnet run --project 06-ai-gateway/GatewayRun -- burst
          dotnet run --project 06-ai-gateway/GatewayRun -- quota [maxCalls]
        """);
    return 1;
}

IConfiguration configuration = new ConfigurationBuilder()
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables()
    .Build();

string deployment = Required(configuration, "FOUNDRY_MODEL_DEPLOYMENT");
string triageEndpoint = Required(configuration, "FOUNDRY_TRIAGE_PROJECT_ENDPOINT");
string summarizerEndpoint = Required(configuration, "FOUNDRY_SUMMARIZER_PROJECT_ENDPOINT");

var credential = new DefaultAzureCredential();
using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

string runsFolder = FindRunsFolder();
Directory.CreateDirectory(runsFolder);
string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
string jsonlPath = Path.Combine(runsFolder, $"{stamp}-{command}.jsonl");

Console.WriteLine($"""
    Command: {command}
    Model deployment: {deployment}
    JSONL: {jsonlPath}
    """);

await using var writer = new StreamWriter(jsonlPath, false, new UTF8Encoding(false));
var records = new List<CallRecord>();

if (command == "one")
{
    string endpoint = projectKey == "summarizer" ? summarizerEndpoint : triageEndpoint;
    records.Add(await CallAsync(http, credential, endpoint, deployment, projectKey, command, 1));
}
else if (command == "burst")
{
    using var cts = new CancellationTokenSource();
    var summarizerRecords = new List<CallRecord>();
    Task summarizer = RunSummarizerAsync(summarizerRecords, cts.Token);
    Task<CallRecord>[] triageCalls = Enumerable.Range(1, BurstCount)
        .Select(i => CallAsync(http, credential, triageEndpoint, deployment, "triage", "burst", i))
        .ToArray();
    CallRecord[] triageRecords = await Task.WhenAll(triageCalls);
    cts.Cancel();
    try { await summarizer; } catch (OperationCanceledException) { }
    records.AddRange(triageRecords);
    records.AddRange(summarizerRecords);
}
else
{
    int n = 0;
    while (n < quotaMax)
    {
        n++;
        CallRecord record = await CallAsync(http, credential, triageEndpoint, deployment, "triage", "quota", n);
        records.Add(record);
        if (record.Status is 403 or 429)
        {
            n++;
            records.Add(await CallAsync(http, credential, triageEndpoint, deployment, "triage", "quota-after", n));
            break;
        }
    }
}

foreach (CallRecord record in records.OrderBy(r => r.StartedUtc).ThenBy(r => r.Index))
{
    await writer.WriteLineAsync(JsonSerializer.Serialize(record, JsonOptions));
    Console.WriteLine($"{record.Project} #{record.Index} {record.Case} status={record.Status} retryAfter={record.RetryAfter ?? "-"} headers={string.Join(",", record.HeaderNames)}");
}

PrintCounts(records);
Console.WriteLine($"Wrote {jsonlPath}");
return 0;

async Task RunSummarizerAsync(List<CallRecord> summarizerRecords, CancellationToken cancellationToken)
{
    int index = 0;
    while (!cancellationToken.IsCancellationRequested)
    {
        index++;
        CallRecord record = await CallAsync(http, credential, summarizerEndpoint, deployment, "summarizer", "burst-summarizer", index);
        summarizerRecords.Add(record);

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(SummarizerIntervalSeconds), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            break;
        }
    }
}

static async Task<CallRecord> CallAsync(
    HttpClient http,
    TokenCredential credential,
    string projectEndpoint,
    string deployment,
    string project,
    string caseName,
    int index)
{
    AccessToken token = await credential.GetTokenAsync(
        new TokenRequestContext(["https://ai.azure.com/.default"]),
        CancellationToken.None);

    using var request = new HttpRequestMessage(HttpMethod.Post, $"{projectEndpoint.TrimEnd('/')}/openai/v1/responses");
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
    request.Content = new StringContent(
        JsonSerializer.Serialize(new
        {
            model = deployment,
            input = Prompt,
            max_output_tokens = 200
        }),
        Encoding.UTF8,
        "application/json");

    DateTimeOffset started = DateTimeOffset.UtcNow;
    using HttpResponseMessage response = await http.SendAsync(request);
    string body = await response.Content.ReadAsStringAsync();
    string[] headerNames = response.Headers
        .Concat(response.Content.Headers)
        .Select(h => h.Key)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    string? retryAfter = null;
    if (response.Headers.RetryAfter?.Delta is TimeSpan delta)
    {
        retryAfter = ((int)delta.TotalSeconds).ToString();
    }
    else if (response.Headers.TryGetValues("Retry-After", out IEnumerable<string>? values))
    {
        retryAfter = values.FirstOrDefault();
    }

    return new CallRecord(
        project,
        caseName,
        index,
        (int)response.StatusCode,
        retryAfter,
        headerNames,
        started,
        (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds,
        Truncate(body, 500));
}

static void PrintCounts(IEnumerable<CallRecord> records)
{
    foreach (IGrouping<string, CallRecord> group in records.GroupBy(r => r.Project + "/" + r.Case))
    {
        string counts = string.Join(", ", group.GroupBy(r => r.Status).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"));
        Console.WriteLine($"{group.Key}: {counts}");
    }
}

static bool TryParse(string[] args, out string command, out string projectKey, out int quotaMax)
{
    command = args[0].ToLowerInvariant();
    projectKey = "triage";
    quotaMax = DefaultQuotaMaxCalls;

    if (command == "one" && args.Length == 2 && args[1] is "triage" or "summarizer")
    {
        projectKey = args[1];
        return true;
    }

    if (command == "burst" && args.Length == 1)
    {
        return true;
    }

    if (command == "quota" && args.Length is 1 or 2)
    {
        if (args.Length == 2 && (!int.TryParse(args[1], out quotaMax) || quotaMax < 1))
        {
            return false;
        }

        return true;
    }

    return false;
}

static string Required(IConfiguration configuration, string name)
{
    string? value = configuration[name];
    if (string.IsNullOrWhiteSpace(value))
    {
        Console.Error.WriteLine($"Set {name}. Use an environment variable, or: dotnet user-secrets set {name} \"...\" --project 06-ai-gateway/GatewayRun");
        Environment.Exit(1);
    }

    return value.Trim();
}

static string FindRunsFolder()
{
    string dir = Directory.GetCurrentDirectory();
    for (int i = 0; i < 6; i++)
    {
        if (Directory.Exists(Path.Combine(dir, "06-ai-gateway")))
        {
            return Path.Combine(dir, "06-ai-gateway", "runs");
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

static string Truncate(string text, int max) =>
    text.Length <= max ? text : text[..max];

internal sealed record CallRecord(
    string Project,
    string Case,
    int Index,
    int Status,
    string? RetryAfter,
    IReadOnlyList<string> HeaderNames,
    DateTimeOffset StartedUtc,
    int ElapsedMs,
    string BodyPreview);
