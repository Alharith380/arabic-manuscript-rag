using System.Net.Http.Headers;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ManuscriptRag.Infrastructure.ExternalServices.Whisper;

public class WhisperTranscriptionService : IAudioTranscriptionService
{
    private readonly HttpClient _httpClient;
    private readonly WhisperApiOptions _options;
    private readonly ILogger<WhisperTranscriptionService> _logger;

    public WhisperTranscriptionService(
        HttpClient httpClient,
        IOptions<WhisperApiOptions> options,
        ILogger<WhisperTranscriptionService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<TranscriptionResult> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string mimeType,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Transcribing audio file {FileName} ({MimeType})", fileName, mimeType);

        using var content = new MultipartFormDataContent();
        var streamContent = new StreamContent(audioStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
        content.Add(streamContent, "file", fileName);

        var response = await _httpClient.PostAsync("/transcribe", content, ct);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct);
        var result = System.Text.Json.JsonSerializer.Deserialize<WhisperResponse>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        _logger.LogInformation(
            "Transcription complete: {Length} characters, language={Language}",
            result?.Text?.Length ?? 0, result?.Language ?? "unknown");

        return new TranscriptionResult
        {
            Text = result?.Text ?? string.Empty,
            Language = result?.Language ?? string.Empty,
            DurationSeconds = result?.Duration ?? 0
        };
    }

    private class WhisperResponse
    {
        public string Text { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public double Duration { get; set; }
    }
}
