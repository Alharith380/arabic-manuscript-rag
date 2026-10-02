namespace ManuscriptRag.Domain.Interfaces.Services;

public interface IAudioTranscriptionService
{
    Task<TranscriptionResult> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string mimeType,
        CancellationToken ct = default);
}
