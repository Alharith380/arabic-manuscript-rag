namespace ManuscriptRag.API.Models.Requests;

public class ProcessImageRequest
{
    public IFormFile Image { get; set; } = null!;
}
