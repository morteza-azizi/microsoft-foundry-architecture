namespace RunbookRag;

/// <summary>A runbook as it sits on disk: front matter plus a markdown body.</summary>
public sealed record Runbook(
    string Id,
    string Title,
    string Status,
    string Version,
    string Owner,
    string Url,
    string Body)
{
    public bool IsCurrent => Status.Equals("current", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<Runbook> LoadAll(string folder) =>
        Directory.GetFiles(folder, "*.md")
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(Parse)
            .ToList();

    /// <summary>
    /// Minimal front matter parser: "key: value" lines between two "---" lines.
    /// Enough for this corpus; use YamlDotNet for anything richer.
    /// </summary>
    public static Runbook Parse(string path)
    {
        var lines = File.ReadAllLines(path);
        if (lines.Length == 0 || lines[0].Trim() != "---")
            throw new FormatException($"{path}: missing front matter.");

        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var i = 1;
        for (; i < lines.Length && lines[i].Trim() != "---"; i++)
        {
            var sep = lines[i].IndexOf(':');
            if (sep > 0) meta[lines[i][..sep].Trim()] = lines[i][(sep + 1)..].Trim();
        }

        var body = string.Join('\n', lines.Skip(i + 1)).Trim();
        string Get(string key) => meta.TryGetValue(key, out var v) ? v : throw new FormatException($"{path}: front matter has no '{key}'.");

        return new Runbook(Get("id"), Get("title"), Get("status"), Get("version"), Get("owner"), Get("url"), body);
    }
}
