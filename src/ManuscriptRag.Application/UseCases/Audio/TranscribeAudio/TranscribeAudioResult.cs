namespace ManuscriptRag.Application.UseCases.Audio.TranscribeAudio;

public record TranscribeAudioResult(
    string TranscribedText,
    string Language,
    IReadOnlyList<SearchResultDto>? SearchResults = null
);

public class SearchResultDto
{
    public string DocumentName { get; init; } = string.Empty;
    public int? PageNumber { get; init; }
    public int ChunkIndex { get; init; }
    public double Score { get; init; }
    public string Text { get; init; } = string.Empty;
}
