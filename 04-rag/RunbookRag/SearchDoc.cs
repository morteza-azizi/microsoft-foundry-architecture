using System.Text.Json.Serialization;

namespace RunbookRag;

/// <summary>The shape of one document in the Azure AI Search index (one chunk).</summary>
public sealed class SearchDoc
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("docId")] public string DocId { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("section")] public string Section { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    /// <summary>The Foundry Azure AI Search tool uses url (and title) to build citations.</summary>
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("content")] public string Content { get; set; } = "";
    [JsonPropertyName("contentVector")] public ReadOnlyMemory<float> ContentVector { get; set; }
}
