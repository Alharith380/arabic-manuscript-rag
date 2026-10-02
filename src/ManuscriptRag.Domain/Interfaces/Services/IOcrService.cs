namespace ManuscriptRag.Domain.Interfaces.Services;

public interface IOcrService
{
    Task<OcrResult> ExtractTextAsync(string imageBase64, string mimeType, CancellationToken ct = default);
}
