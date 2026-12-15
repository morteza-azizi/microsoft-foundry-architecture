using Azure.Search.Documents;
using Azure.Search.Documents.Models;

namespace RunbookRag;

public sealed record RetrievedChunk(string Id, string DocId, string Title, string Section, string Status, string Url, string Content, double? Score, double? RerankerScore);

/// <summary>The query flow, part 1: question → embedding → hybrid search (keyword + vector, optionally semantic reranking).</summary>
public sealed class Retriever(RagSettings settings, Clients clients)
{
    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(string indexName, string question, string? filter = null)
    {
        var queryVector = await clients.EmbedAsync(question);

        var options = new SearchOptions
        {
            Size = settings.Search.TopK,
            Filter = filter,
            Select = { "id", "docId", "title", "section", "status", "url", "content" },
            VectorSearch = new VectorSearchOptions
            {
                Queries =
                {
                    new VectorizedQuery(queryVector)
                    {
                        KNearestNeighborsCount = settings.Search.TopK,
                        Fields = { "contentVector" }
                    }
                }
            }
        };

        if (settings.Search.UseSemanticRanker)
        {
            options.QueryType = SearchQueryType.Semantic;
            options.SemanticSearch = new SemanticSearchOptions { SemanticConfigurationName = IndexSetup.SemanticConfig };
        }

        // Passing the question as search text too makes this a hybrid query.
        var response = await clients.SearchClient(indexName).SearchAsync<SearchDoc>(question, options);

        var chunks = new List<RetrievedChunk>();
        await foreach (var r in response.Value.GetResultsAsync())
        {
            var d = r.Document;
            chunks.Add(new RetrievedChunk(d.Id, d.DocId, d.Title, d.Section, d.Status, d.Url, d.Content, r.Score, r.SemanticSearch?.RerankerScore));
        }
        return chunks;
    }
}
