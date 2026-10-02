namespace ManuscriptRag.Infrastructure.ExternalServices.Whisper;

public class WhisperApiOptions
{
    public const string SectionName = "WhisperApi";
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public int TimeoutSeconds { get; set; } = 300;
    public int MaxFileSizeBytes { get; set; } = 100 * 1024 * 1024;
}
