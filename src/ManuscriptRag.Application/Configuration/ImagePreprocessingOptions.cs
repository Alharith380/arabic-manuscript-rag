namespace ManuscriptRag.Application.Configuration;

/// <summary>
/// Controls everything that happens to a scanned sheet before the OCR provider sees it.
/// The whole pipeline is best effort: each step is skipped when it is disabled or when the
/// evidence for it is too weak, and skipped steps are reported in
/// <c>PreprocessedDocument.Notes</c>.
/// </summary>
public class ImagePreprocessingOptions
{
    public const string SectionName = "ImagePreprocessing";

    /// <summary>Master switch. When false the uploaded bytes go to the OCR provider untouched.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Longest side (px) of the working image; larger scans are shrunk to keep latency and payload low.</summary>
    public int MaxDimension { get; set; } = 3000;

    /// <summary>Detect upright orientation (0/90/180/270) and rotate accordingly before OCR.</summary>
    public bool AutoOrient { get; set; } = true;

    /// <summary>How much stronger the horizontal text line evidence must be before transposing the image.</summary>
    public double OrientationEvidenceRatio { get; set; } = 1.5;

    /// <summary>Minimum asymmetry of the ink mass inside text lines before a 180 degree flip is applied.</summary>
    public double OrientationFlipMargin { get; set; } = 0.06;

    public bool CropBorders { get; set; } = true;

    /// <summary>Padding kept around the detected content, as a percentage of the content size.</summary>
    public double CropPaddingPercent { get; set; } = 1.5;

    /// <summary>Minimum share of a row/column that must be ink for it to count as content.</summary>
    public double CropInkThresholdRatio { get; set; } = 0.004;

    public bool Deskew { get; set; } = true;

    /// <summary>Largest tilt that will be searched for and corrected.</summary>
    public double MaxSkewDegrees { get; set; } = 8.0;

    /// <summary>Tilts smaller than this are ignored to avoid needless resampling.</summary>
    public double MinSkewDegrees { get; set; } = 0.25;

    public bool SplitSpreadPages { get; set; } = true;

    /// <summary>Only sheets at least this much wider than tall are considered two page spreads.</summary>
    public double SplitMinAspectRatio { get; set; } = 1.3;

    /// <summary>Half width of the band around the horizontal centre that is searched for the gutter.</summary>
    public double SplitSearchBandPercent { get; set; } = 12.0;

    /// <summary>Each half of a split sheet must carry at least this share of the total ink.</summary>
    public double SplitMinPageInkShare { get; set; } = 0.15;

    public bool NormalizeContrast { get; set; } = true;

    /// <summary>Percentile of the histogram mapped to black.</summary>
    public double ContrastLowPercentile { get; set; } = 1.0;

    /// <summary>Percentile of the histogram mapped to white.</summary>
    public double ContrastHighPercentile { get; set; } = 99.0;

    /// <summary>Gamma > 1 brightens midtones (faded ink on dark paper), 1 keeps the plain stretch.</summary>
    public double ContrastGamma { get; set; } = 1.0;

    /// <summary>Hard binarisation. Helpful for clean printed pages, risky for faded handwriting.</summary>
    public bool Binarize { get; set; } = false;

    /// <summary>Output container: <c>jpeg</c> (smaller) or <c>png</c> (lossless).</summary>
    public string OutputFormat { get; set; } = "jpeg";

    /// <summary>JPEG quality, used only when <see cref="OutputFormat"/> is jpeg.</summary>
    public int OutputQuality { get; set; } = 92;
}
