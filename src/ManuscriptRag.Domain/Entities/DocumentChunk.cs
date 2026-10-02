namespace ManuscriptRag.Domain.Entities;

public class DocumentChunk
{
    public Guid Id { get; private set; }
    public Guid DocumentId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public float[] Embedding { get; private set; } = Array.Empty<float>();
    public int ChunkIndex { get; private set; }
    public int StartChar { get; private set; }
    public int EndChar { get; private set; }
    public int? PageNumber { get; private set; }

    private DocumentChunk() { }

    public static DocumentChunk Create(
        Guid documentId,
        string text,
        float[] embedding,
        int chunkIndex,
        int startChar,
        int endChar,
        int? pageNumber = null)
    {
        return new DocumentChunk
        {
            Id = Guid.NewGuid(),
            DocumentId = documentId,
            Text = text,
            Embedding = embedding,
            ChunkIndex = chunkIndex,
            StartChar = startChar,
            EndChar = endChar,
            PageNumber = pageNumber
        };
    }
}
