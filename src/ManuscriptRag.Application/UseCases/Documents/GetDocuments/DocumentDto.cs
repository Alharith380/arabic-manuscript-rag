namespace ManuscriptRag.Application.UseCases.Documents.GetDocuments;

public record DocumentDto(
    Guid Id,
    string FileName,
    string Status,
    string? ExtractedText,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    int ChunkCount
);
