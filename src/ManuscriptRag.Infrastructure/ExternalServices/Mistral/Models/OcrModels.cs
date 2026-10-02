namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;

public class OcrRequest
{
    public string Model { get; set; } = "mistral-ocr-latest";
    public OcrDocument Document { get; set; } = new();
}

public class OcrDocument
{
    public string Type { get; set; } = "image_url";
    public string ImageUrl { get; set; } = string.Empty;
}

public class OcrResponse
{
    public List<OcrPage> Pages { get; set; } = new();
}

public class OcrPage
{
    public int Index { get; set; }
    public string Markdown { get; set; } = string.Empty;
}
