namespace ManuscriptRag.API.Models.Requests;

public class TranscribeAudioRequest
{
    public IFormFile Audio { get; set; } = null!;
    public bool SearchAfterTranscription { get; set; } = true;
    public int TopK { get; set; } = 5;
}
