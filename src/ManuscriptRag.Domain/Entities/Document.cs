namespace ManuscriptRag.Domain.Entities;

public class Document
{
    private readonly List<DocumentChunk> _chunks = new();

    public Guid Id { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ImagePath { get; private set; } = string.Empty;
    public string? ExtractedText { get; private set; }
    public string? ContentHash { get; private set; }
    public Enums.DocumentStatus Status { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public IReadOnlyCollection<DocumentChunk> Chunks => _chunks.AsReadOnly();

    private Document() { }

    public static Document Create(string fileName, string imagePath)
    {
        return new Document
        {
            Id = Guid.NewGuid(),
            FileName = fileName,
            ImagePath = imagePath,
            Status = Enums.DocumentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void SetExtractedText(string text)
    {
        ExtractedText = text;
    }

    public void SetImagePath(string path)
    {
        ImagePath = path;
    }

    public void SetContentHash(string hash)
    {
        ContentHash = hash;
    }

    /// <summary>
    /// Pending -> Processing
    /// </summary>
    public void MarkAsProcessing()
    {
        Status = Enums.DocumentStatus.Processing;
    }

    /// <summary>
    /// Processing -> Completed
    /// </summary>
    public void MarkAsCompleted()
    {
        Status = Enums.DocumentStatus.Completed;
        ProcessedAt = DateTime.UtcNow;
        FailureReason = null;
    }

    /// <summary>
    /// Any active state -> Failed. Records the failure reason for diagnostics.
    /// </summary>
    public void MarkAsFailed(string? reason = null)
    {
        Status = Enums.DocumentStatus.Failed;
        FailureReason = reason;
    }

    public void AddChunk(DocumentChunk chunk)
    {
        _chunks.Add(chunk);
    }

    public void ClearChunks()
    {
        _chunks.Clear();
    }
}
