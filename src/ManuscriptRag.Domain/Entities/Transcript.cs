namespace ManuscriptRag.Domain.Entities;

public class Transcript
{
    public Guid Id { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string MimeType { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
    public string? Language { get; private set; }
    public double? DurationSeconds { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private Transcript() { }

    public static Transcript Create(
        string fileName,
        string mimeType,
        string text,
        string? language,
        double? durationSeconds)
    {
        return new Transcript
        {
            Id = Guid.NewGuid(),
            FileName = fileName,
            MimeType = mimeType,
            Text = text,
            Language = language,
            DurationSeconds = durationSeconds,
            CreatedAt = DateTime.UtcNow
        };
    }
}