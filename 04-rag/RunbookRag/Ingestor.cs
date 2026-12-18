namespace RunbookRag;

/// <summary>
/// The knowledge flow: documents → filter → chunk → embed → index.
/// The filter is the decision that matters: what is allowed to become retrievable.
/// </summary>
public sealed class Ingestor(RagSettings settings, Clients clients)
{
    public async Task RunAsync(string indexName, bool includeSuperseded)
    {
        Console.WriteLine($"Ingesting into '{indexName}' (include superseded: {includeSuperseded})");

        var indexClient = clients.IndexClient();
        await IndexSetup.RecreateAsync(indexClient, indexName, settings);
        Console.WriteLine("  index recreated");

        var docs = new List<SearchDoc>();
        foreach (var runbook in Runbook.LoadAll(settings.CorpusPath))
        {
            // 1. Lifecycle is an ingestion concern. A superseded runbook never reaches the index.
            if (!runbook.IsCurrent && !includeSuperseded)
            {
                Console.WriteLine($"  skip   {runbook.Id} (status: {runbook.Status})");
                continue;
            }

            // 2. Chunk by heading.
            var chunks = Chunker.SplitByHeading(runbook);

            // 3. Embed each chunk. Title and section go into the embedded text, so a chunk keeps its context.
            foreach (var chunk in chunks)
            {
                var vector = await clients.EmbedAsync($"{chunk.Title}\n{chunk.Section}\n{chunk.Content}");
                docs.Add(new SearchDoc
                {
                    Id = chunk.Id,
                    DocId = chunk.DocId,
                    Title = chunk.Title,
                    Section = chunk.Section,
                    Status = runbook.Status,
                    Version = runbook.Version,
                    Url = runbook.Url,
                    Content = chunk.Content,
                    ContentVector = vector
                });
            }
            Console.WriteLine($"  add    {runbook.Id} ({chunks.Count} chunks, status: {runbook.Status})");
        }

        // 4. Upload to the index.
        var result = await clients.SearchClient(indexName).UploadDocumentsAsync(docs);
        var failed = result.Value.Results.Count(r => !r.Succeeded);
        Console.WriteLine($"  uploaded {docs.Count} chunks, {failed} failed");
    }
}
