using System.Text;
using OpenAI.Chat;

namespace RunbookRag;

public sealed record RagAnswer(string Question, string Index, IReadOnlyList<RetrievedChunk> Chunks, string Answer);

/// <summary>The query flow, part 2: retrieved chunks → prompt → model → answer with citations.</summary>
public sealed class RawRag(Retriever retriever, Clients clients)
{
    // The grounding rules: the same four lines as the agent (and the article).
    // They are sentences, not controls. The demo shows where they hold and where they don't.
    public const string Instructions = """
        Answer questions about handling failed messages only from the retrieved runbook sections.
        Cite the runbook title and section for every step you give.
        If the retrieved sections do not answer the question, say that the runbooks do not cover it.
        Do not state a queue's configuration from a runbook. Say it must be looked up.
        """;

    // The hand-built flow has to tell the model where the sections are and how they are labelled.
    public const string SystemPrompt = Instructions + "\n" + """
        The retrieved runbook sections are in SOURCES, each labelled [docId#section]. Use that label as the citation.
        """;

    public async Task<RagAnswer> AskAsync(string indexName, string question, string? filter = null)
    {
        // 1. Retrieve.
        var chunks = await retriever.RetrieveAsync(indexName, question, filter);

        // 2. Build the context: every chunk labelled with its source, so the model can cite it.
        var sources = new StringBuilder();
        foreach (var c in chunks)
        {
            sources.AppendLine($"[{c.DocId}#{c.Section}] (status: {c.Status})");
            sources.AppendLine(c.Content);
            sources.AppendLine();
        }

        // 3. Generate.
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage($"SOURCES:\n{sources}\nQUESTION: {question}")
        };
        var completion = await clients.Chat().CompleteChatAsync(messages);

        return new RagAnswer(question, indexName, chunks, completion.Value.Content[0].Text);
    }
}
