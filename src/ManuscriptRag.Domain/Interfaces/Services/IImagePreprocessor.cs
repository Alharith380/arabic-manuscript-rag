namespace ManuscriptRag.Domain.Interfaces.Services;

/// <summary>
/// Normalises and segments a scanned sheet before it is handed to an <see cref="IOcrService"/>:
/// orientation, border/frame trimming, deskew, contrast normalisation and two page split.
///
/// Implementations are responsible for the reading order of the returned pages and must never
/// throw for unusable input: content that cannot be decoded (or that is already handled by the
/// OCR provider itself, such as PDF) is forwarded unchanged as a single page.
/// </summary>
public interface IImagePreprocessor
{
    /// <summary>
    /// Returns one entry per logical page, in reading order.
    /// </summary>
    /// <param name="content">Encoded image (or document) bytes.</param>
    /// <param name="mimeType">Mime type of <paramref name="content"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<PreprocessedDocument> ProcessAsync(
        byte[] content,
        string mimeType,
        CancellationToken ct = default);
}
