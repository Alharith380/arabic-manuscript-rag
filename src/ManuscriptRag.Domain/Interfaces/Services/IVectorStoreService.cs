namespace ManuscriptRag.Domain.Interfaces.Services;

public class SearchResult
{
    public Guid ChunkId { get; set; }
    public Guid DocumentId { get; set; }
    public string DocumentName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public float Score { get; set; }
    public int ChunkIndex { get; set; }
    public int? PageNumber { get; set; }
    public int StartChar { get; set; }
    public int EndChar { get; set; }

    /// <summary>Kind of structural block the chunk came from (paragraph, table, footnote, ...).</summary>
    public string BlockKind { get; set; } = string.Empty;

    /// <summary>Nearest heading above the chunk, when the OCR output had one.</summary>
    public string? Section { get; set; }
}

public interface IVectorStoreService
{
    Task UpsertAsync(
        Guid chunkId,
        float[] embedding,
        IReadOnlyDictionary<string, string> metadata,
        CancellationToken ct = default);

    Task<List<SearchResult>> SearchAsync(
        float[] queryEmbedding,
        int topK = 5,
        CancellationToken ct = default);

    Task DeleteByDocumentAsync(Guid documentId, CancellationToken ct = default);
    Task<int> GetCountAsync(CancellationToken ct = default);
    Task<bool> IsHealthyAsync(CancellationToken ct = default);
}
