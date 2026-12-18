using Azure;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;

namespace RunbookRag;

/// <summary>Creates (or recreates) a runbook index: text fields, one vector field, a vectorizer and a semantic configuration.</summary>
public static class IndexSetup
{
    public const string VectorProfile = "runbook-vector-profile";
    public const string Algorithm = "runbook-hnsw";
    public const string Vectorizer = "runbook-aoai-vectorizer";
    public const string SemanticConfig = "runbook-semantic";

    public static async Task RecreateAsync(SearchIndexClient client, string indexName, RagSettings s)
    {
        try { await client.DeleteIndexAsync(indexName); }
        catch (RequestFailedException e) when (e.Status == 404) { }

        var index = new SearchIndex(indexName)
        {
            Fields =
            {
                new SimpleField("id", SearchFieldDataType.String) { IsKey = true, IsFilterable = true },
                new SimpleField("docId", SearchFieldDataType.String) { IsFilterable = true },
                new SearchableField("title"),
                new SearchableField("section"),
                new SimpleField("status", SearchFieldDataType.String) { IsFilterable = true },
                new SimpleField("version", SearchFieldDataType.String) { IsFilterable = true },
                new SimpleField("url", SearchFieldDataType.String),
                new SearchableField("content"),
                new SearchField("contentVector", SearchFieldDataType.Collection(SearchFieldDataType.Single))
                {
                    IsSearchable = true,
                    VectorSearchDimensions = s.OpenAI.EmbeddingDimensions,
                    VectorSearchProfileName = VectorProfile
                }
            },
            VectorSearch = new VectorSearch
            {
                Algorithms = { new HnswAlgorithmConfiguration(Algorithm) },
                Profiles = { new VectorSearchProfile(VectorProfile, Algorithm) { VectorizerName = Vectorizer } },
                // The vectorizer lets the index embed a query itself. Our own code embeds the query,
                // but the Foundry agent tool sends plain text and relies on this for hybrid search.
                Vectorizers =
                {
                    new AzureOpenAIVectorizer(Vectorizer)
                    {
                        Parameters = new AzureOpenAIVectorizerParameters
                        {
                            ResourceUri = new Uri(s.OpenAI.Endpoint),
                            DeploymentName = s.OpenAI.EmbeddingDeployment,
                            ModelName = new AzureOpenAIModelName(s.OpenAI.EmbeddingModel),
                            // No key: the search service uses its managed identity (needs "Cognitive Services OpenAI User").
                            ApiKey = string.IsNullOrWhiteSpace(s.OpenAI.ApiKey) ? null : s.OpenAI.ApiKey
                        }
                    }
                }
            },
            SemanticSearch = new SemanticSearch
            {
                DefaultConfigurationName = SemanticConfig,
                Configurations =
                {
                    new SemanticConfiguration(SemanticConfig, new SemanticPrioritizedFields
                    {
                        TitleField = new SemanticField("title"),
                        ContentFields = { new SemanticField("content") },
                        KeywordsFields = { new SemanticField("section") }
                    })
                }
            }
        };

        await client.CreateIndexAsync(index);
    }
}
