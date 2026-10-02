namespace ManuscriptRag.Domain.Interfaces.Services;

/// <summary>
/// Output of <see cref="IImagePreprocessor"/>: the logical pages found in one uploaded sheet
/// plus a short trail of what was applied, kept for logging and diagnostics.
/// </summary>
public class PreprocessedDocument
{
    /// <summary>Logical pages in reading order (at least one, unless processing failed hard).</summary>
    public IReadOnlyList<PreprocessedPage> Pages { get; init; } = Array.Empty<PreprocessedPage>();

    /// <summary>
    /// False when the original bytes were forwarded untouched (preprocessing disabled, container
    /// format handled by the provider, or an unreadable image).
    /// </summary>
    public bool WasPreprocessed { get; init; }

    /// <summary>Steps that were applied or intentionally skipped, in order.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>Builds the single page result for content that must not be touched.</summary>
    public static PreprocessedDocument PassThrough(byte[] content, string mimeType, string reason) => new()
    {
        WasPreprocessed = false,
        Notes = new[] { $"pass-through: {reason}" },
        Pages = new[]
        {
            new PreprocessedPage
            {
                PageNumber = 1,
                Content = content,
                MimeType = mimeType
            }
        }
    };
}

/// <summary>
/// A single raster page produced by <see cref="IImagePreprocessor"/>, ready for OCR.
/// </summary>
public class PreprocessedPage
{
    /// <summary>1-based logical page number in reading order.</summary>
    public int PageNumber { get; init; }

    /// <summary>Encoded image bytes, in <see cref="MimeType"/> format.</summary>
    public byte[] Content { get; init; } = Array.Empty<byte>();

    /// <summary>Mime type of <see cref="Content"/> (0 when not preprocessed).</summary>
    public string MimeType { get; init; } = "image/png";

    public int Width { get; init; }

    public int Height { get; init; }

    /// <summary>
    /// Measured tilt of the text baselines in degrees. Positive values mean the lines fall
    /// towards the right edge, so the geometric correction is a clockwise rotation of the same
    /// magnitude in the opposite direction.
    /// </summary>
    public double SkewAngleDegrees { get; init; }

    /// <summary>Rotation actually applied to the sheet in degrees (clockwise for positive values).</summary>
    public double AppliedRotationDegrees { get; init; }

    /// <summary>True when this page was cut out of a two page spread.</summary>
    public bool SplitFromSpread { get; init; }

    /// <summary>True when scanner background, borders or frame rules were trimmed away.</summary>
    public bool BordersCropped { get; init; }
}
