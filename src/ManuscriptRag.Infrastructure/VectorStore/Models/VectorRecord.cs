namespace ManuscriptRag.Infrastructure.VectorStore.Models;

public class VectorRecord
{
    public Guid Id { get; set; }
    public float[] Embedding { get; set; } = Array.Empty<float>();
    public Dictionary<string, string> Metadata { get; set; } = new();
}
