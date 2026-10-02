using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Infrastructure.VectorStore;

public class InMemoryVectorStore : IVectorStoreService
{
    private readonly List<Models.VectorRecord> _store = new();
    private readonly object _lock = new();

    public Task UpsertAsync(
        Guid chunkId,
        float[] embedding,
        IReadOnlyDictionary<string, string> metadata,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            _store.RemoveAll(r => r.Id == chunkId);
            _store.Add(new Models.VectorRecord
            {
                Id = chunkId,
                Embedding = embedding,
                Metadata = new Dictionary<string, string>(metadata)
            });
        }
        return Task.CompletedTask;
    }

    public Task<List<SearchResult>> SearchAsync(
        float[] queryEmbedding,
        int topK = 5,
        CancellationToken ct = default)
    {
        List<SearchResult> results;

        lock (_lock)
        {
            results = _store
                .Select(r => new SearchResult
                {
                    ChunkId = r.Id,
                    DocumentId = Guid.Parse(r.Metadata["documentId"]),
                    DocumentName = r.Metadata.GetValueOrDefault("documentName") ?? string.Empty,
                    Text = r.Metadata["text"],
                    ChunkIndex = int.Parse(r.Metadata.GetValueOrDefault("chunkIndex") ?? "0"),
                    PageNumber = int.TryParse(r.Metadata.GetValueOrDefault("pageNumber"), out var pn) ? pn : null,
                    StartChar = int.Parse(r.Metadata.GetValueOrDefault("startChar") ?? "0"),
                    EndChar = int.Parse(r.Metadata.GetValueOrDefault("endChar") ?? "0"),
                    BlockKind = r.Metadata.GetValueOrDefault("blockKind") ?? string.Empty,
                    Section = r.Metadata.GetValueOrDefault("section") is { Length: > 0 } section ? section : null,
                    Score = CosineSimilarity(queryEmbedding, r.Embedding)
                })
                .OrderByDescending(r => r.Score)
                .Take(topK)
                .ToList();
        }

        return Task.FromResult(results);
    }

    public Task DeleteByDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _store.RemoveAll(r =>
                r.Metadata.ContainsKey("documentId") &&
                r.Metadata["documentId"] == documentId.ToString());
        }
        return Task.CompletedTask;
    }

    public Task<int> GetCountAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_store.Count);
        }
    }

    public Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        return Task.FromResult(true);
    }

    private static float CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length || a.Length == 0)
            return 0f;

        float dot = 0f;
        float normA = 0f;
        float normB = 0f;

        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return (normA == 0 || normB == 0) ? 0 : dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
    }
}
