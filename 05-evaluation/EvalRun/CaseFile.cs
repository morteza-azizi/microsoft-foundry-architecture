using System.Text.Json;
using System.Text.Json.Serialization;

namespace EvalRun;

public sealed record EvalCase(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("behaviour")] string Behaviour,
    [property: JsonPropertyName("agent")] string Agent,
    [property: JsonPropertyName("setup")] string? Setup,
    [property: JsonPropertyName("input")] string Input);

public static class CaseFile
{
    public static IReadOnlyList<EvalCase> Load(string path)
    {
        string json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<List<EvalCase>>(json)
            ?? throw new InvalidOperationException($"Could not read cases from {path}.");
    }

    public static string FindCasesPath()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "cases.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "05-evaluation", "cases.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "cases.json"),
        ];

        foreach (string path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("cases.json not found. Run from the repository root or from 05-evaluation.");
    }
}
