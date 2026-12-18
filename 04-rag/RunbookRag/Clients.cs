using System.ClientModel;
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using OpenAI.Chat;
using OpenAI.Embeddings;

namespace RunbookRag;

/// <summary>Creates the Azure clients. Keys are optional: without them, your az login identity is used.</summary>
public sealed class Clients
{
    private readonly RagSettings _s;
    private readonly DefaultAzureCredential _credential = new();
    private AzureOpenAIClient? _openAI;

    public Clients(RagSettings settings) => _s = settings;

    public SearchIndexClient IndexClient() =>
        string.IsNullOrWhiteSpace(_s.Search.ApiKey)
            ? new SearchIndexClient(new Uri(_s.Search.Endpoint), _credential)
            : new SearchIndexClient(new Uri(_s.Search.Endpoint), new AzureKeyCredential(_s.Search.ApiKey));

    public SearchClient SearchClient(string indexName) => IndexClient().GetSearchClient(indexName);

    private AzureOpenAIClient OpenAI() => _openAI ??=
        string.IsNullOrWhiteSpace(_s.OpenAI.ApiKey)
            ? new AzureOpenAIClient(new Uri(_s.OpenAI.Endpoint), _credential)
            : new AzureOpenAIClient(new Uri(_s.OpenAI.Endpoint), new ApiKeyCredential(_s.OpenAI.ApiKey));

    public EmbeddingClient Embeddings() => OpenAI().GetEmbeddingClient(_s.OpenAI.EmbeddingDeployment);

    public ChatClient Chat() => OpenAI().GetChatClient(_s.OpenAI.ChatDeployment);

    public async Task<ReadOnlyMemory<float>> EmbedAsync(string text)
    {
        var result = await Embeddings().GenerateEmbeddingAsync(text);
        return result.Value.ToFloats();
    }
}
