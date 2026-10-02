namespace ManuscriptRag.Application.UseCases.Documents.ProcessImage;

public record ProcessImageResult(
    Guid DocumentId,
    string ExtractedText,
    int ChunkCount,
    DocumentStatusDto Status
);

public enum DocumentStatusDto
{
    Pending,
    Processing,
    Completed,
    Failed
}
