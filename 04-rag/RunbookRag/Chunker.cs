using System.Text;

namespace RunbookRag;

/// <summary>One retrievable piece of a runbook: one "## " section.</summary>
public sealed record Chunk(string Id, string DocId, string Title, string Section, string Content);

public static class Chunker
{
    /// <summary>
    /// Splits a runbook by its "## " headings. One section becomes one chunk.
    /// Why by heading and not by token count: a fixed window can cut between a cause, a check and an action.
    /// Runbook sections are short and self-contained, so the heading is the natural cut.
    /// </summary>
    public static IReadOnlyList<Chunk> SplitByHeading(Runbook doc)
    {
        var chunks = new List<Chunk>();
        string? section = null;
        var text = new StringBuilder();

        void Flush()
        {
            if (section is null || text.Length == 0) return;
            var slug = Slug(section);
            chunks.Add(new Chunk(
                Id: $"{doc.Id}--{slug}",           // index keys allow letters, digits, _ - =
                DocId: doc.Id,
                Title: doc.Title,
                Section: section,
                Content: text.ToString().Trim()));
            text.Clear();
        }

        foreach (var line in doc.Body.Split('\n'))
        {
            if (line.StartsWith("## "))
            {
                Flush();
                section = line[3..].Trim();
            }
            else if (section is not null && !line.StartsWith("# "))
            {
                text.AppendLine(line);
            }
        }
        Flush();
        return chunks;
    }

    private static string Slug(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.ToLowerInvariant())
            sb.Append(char.IsLetterOrDigit(c) ? c : '-');
        return string.Join('-', sb.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
    }
}
