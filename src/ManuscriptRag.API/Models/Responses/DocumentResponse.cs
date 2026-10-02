namespace ManuscriptRag.API.Models.Responses;

public record DocumentResponse(
    Guid Id,
    string FileName,
    string Status,
    string? ExtractedText,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    int ChunkCount
);
