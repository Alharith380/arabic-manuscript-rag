namespace ManuscriptRag.Domain.Interfaces.Services;

public class TranscriptionResult
{
    public string Text { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public double DurationSeconds { get; init; }
}
