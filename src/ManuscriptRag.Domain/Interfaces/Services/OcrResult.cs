namespace ManuscriptRag.Domain.Interfaces.Services;

/// <summary>
/// Result of an OCR extraction. Carries the extracted text plus optional
/// page-level information so the pipeline can preserve source page numbers.
/// </summary>
public class OcrResult
{
    public string Text { get; init; } = string.Empty;
    public int PageCount { get; init; }
    public IReadOnlyList<OcrPage> Pages { get; init; } = Array.Empty<OcrPage>();
}

public class OcrPage
{
    public int PageNumber { get; init; }
    public string Markdown { get; init; } = string.Empty;
}
