using System.Text.Json.Serialization;

namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;

public class EmbeddingRequest
{
    public string Model { get; set; } = "mistral-embed";

    /// <summary>
    /// The API expects the singular field <c>input</c> (the Python/TypeScript SDKs expose it as
    /// <c>inputs</c> and rename it on the wire). The serializer's snake_case policy would emit
    /// <c>"inputs"</c>, which the endpoint rejects as a missing required <c>input</c>, so the wire
    /// name is pinned here instead of relying on the policy.
    /// </summary>
    [JsonPropertyName("input")]
    public List<string> Inputs { get; set; } = new();
}

public class EmbeddingResponse
{
    public List<EmbeddingData> Data { get; set; } = new();
}

public class EmbeddingData
{
    public int Index { get; set; }
    public List<float> Embedding { get; set; } = new();
}
