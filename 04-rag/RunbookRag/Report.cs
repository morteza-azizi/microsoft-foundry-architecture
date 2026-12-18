using System.Text;

namespace RunbookRag;

/// <summary>Prints results to the console and writes them as markdown into 04-rag/runs/.</summary>
public static class Report
{
    public static void PrintChunks(IReadOnlyList<RetrievedChunk> chunks)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine("Retrieved chunks:");
        var rank = 1;
        foreach (var c in chunks)
        {
            var rerank = c.RerankerScore is null ? "" : $"  rerank {c.RerankerScore:0.00}";
            Console.WriteLine($"  {rank++}. {c.Id,-60} score {c.Score:0.000}{rerank}  [{c.Status}]");
        }
        Console.ResetColor();
    }

    public static void PrintAnswer(string answer)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine();
        Console.WriteLine(answer);
        Console.ResetColor();
        Console.WriteLine();
    }

    public static string ToMarkdown(DemoCase c, RagAnswer a, string mode, string chunksLabel = "Chunks returned by the search")
    {
        var sb = new StringBuilder();
        sb.AppendLine($"## Case {c.Key}: {c.Name} ({mode})");
        sb.AppendLine();
        sb.AppendLine($"**Question:** {c.Question}  ");
        sb.AppendLine($"**Index:** `{a.Index}`  ");
        sb.AppendLine($"**Look for:** {c.WhatToLookFor}");
        sb.AppendLine();
        if (a.Chunks.Count > 0)
        {
            sb.AppendLine($"**{chunksLabel}:**");
            sb.AppendLine();
            sb.AppendLine("| # | Chunk | Score | Reranker | Status |");
            sb.AppendLine("|---|---|---|---|---|");
            var i = 1;
            foreach (var ch in a.Chunks)
                sb.AppendLine($"| {i++} | `{ch.Id}` | {ch.Score:0.000} | {ch.RerankerScore:0.00} | {ch.Status} |");
            sb.AppendLine();
        }
        sb.AppendLine("**Answer:**");
        sb.AppendLine();
        foreach (var line in a.Answer.Split('\n')) sb.AppendLine($"> {line}");
        sb.AppendLine();
        return sb.ToString();
    }

    public static string Save(RagSettings s, string name, string markdown)
    {
        Directory.CreateDirectory(s.RunsPath);
        var path = Path.Combine(s.RunsPath, $"{DateTime.Now:yyyyMMdd-HHmmss}-{name}.md");
        File.WriteAllText(path, markdown);
        return path;
    }
}
