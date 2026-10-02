using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// ImageSharp based pre-processing chain for scanned sheets, run before the OCR provider.
///
/// Order of operations (each one optional through <see cref="ImagePreprocessingOptions"/>):
/// decode + shrink -> orientation -> content box (borders/frame) -> deskew -> fold split ->
/// contrast normalisation / binarisation -> re-encode.
///
/// Every measurement (orientation, content box, skew, fold) is taken on a downscaled copy and
/// then applied to the full resolution sheet, so a large photo stays cheap while OCR still sees
/// the original detail.
/// </summary>
public sealed class ImageSharpPreprocessor : IImagePreprocessor
{
    /// <summary>Longest side of the copy used by the measurement passes.</summary>
    private const int AnalysisMaxDimension = 1000;

    /// <summary>Minimum score gain of the deskew search before a rotation is applied.</summary>
    private const double MinimumDeskewConfidence = 1.02;

    private readonly ImagePreprocessingOptions _options;
    private readonly ILogger<ImageSharpPreprocessor> _logger;

    public ImageSharpPreprocessor(
        ImagePreprocessingOptions options,
        ILogger<ImageSharpPreprocessor> logger)
    {
        _options = options;
        _logger = logger;
    }

    public Task<PreprocessedDocument> ProcessAsync(
        byte[] content,
        string mimeType,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (content.Length == 0)
            return Task.FromResult(PreprocessedDocument.PassThrough(content, mimeType, "empty upload"));

        if (!_options.Enabled)
            return Task.FromResult(PreprocessedDocument.PassThrough(content, mimeType, "preprocessing disabled"));

        if (IsProviderHandled(content, mimeType))
        {
            return Task.FromResult(PreprocessedDocument.PassThrough(
                content, mimeType, "container format handled by the OCR provider"));
        }

        try
        {
            return Task.FromResult(Process(content));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex, "Image pre-processing failed, the original upload is forwarded to the OCR provider");

            return Task.FromResult(PreprocessedDocument.PassThrough(
                content, mimeType, $"unreadable image ({ex.Message})"));
        }
    }

    private PreprocessedDocument Process(byte[] content)
    {
        var sheet = GrayImage.Load(content, _options.MaxDimension);
        var notes = new List<string> { $"loaded {sheet.Width}x{sheet.Height}" };
        var rotation = 0.0;

        if (_options.AutoOrient)
        {
            var analysis = sheet.Downscale(AnalysisMaxDimension);
            var orientation = OrientationDetector.Detect(
                analysis, _options.OrientationEvidenceRatio, _options.OrientationFlipMargin);

            if (orientation.Degrees != 0)
            {
                sheet = PixelRotator.RotateClockwise(sheet, orientation.Degrees);
                rotation += orientation.Degrees;
                notes.Add($"rotated {orientation.Degrees}deg (line evidence {orientation.TransposeRatio:0.00}x, ink balance {orientation.FlipEvidence:+0.000;-0.000;0})");
            }
            else
            {
                notes.Add($"orientation kept (line evidence {orientation.TransposeRatio:0.00}x, ink balance {orientation.FlipEvidence:+0.000;-0.000;0})");
            }
        }

        var cropped = false;

        if (_options.CropBorders)
        {
            var analysis = sheet.Downscale(AnalysisMaxDimension);
            var box = ContentCropper.FindContentBox(
                analysis, _options.CropPaddingPercent, _options.CropInkThresholdRatio);

            if (box is { } contentBox)
            {
                sheet = sheet.Crop(Scale(contentBox, analysis, sheet));
                cropped = true;
                notes.Add($"cropped to {sheet.Width}x{sheet.Height}");
            }
            else
            {
                notes.Add("borders kept (no meaningful content box)");
            }
        }

        var skew = 0.0;

        if (_options.Deskew)
        {
            var analysis = sheet.Downscale(AnalysisMaxDimension);
            skew = SkewEstimator.Estimate(analysis, _options.MaxSkewDegrees, out var confidence);
            var corrected = -skew;

            if (Math.Abs(skew) >= _options.MinSkewDegrees && confidence >= MinimumDeskewConfidence)
            {
                sheet = PixelRotator.RotateClockwise(sheet, corrected);
                rotation += corrected;
                notes.Add($"deskewed {corrected:0.00}deg (measured {skew:0.00}deg, gain {confidence:0.00}x)");
            }
            else
            {
                notes.Add($"deskew skipped (measured {skew:0.00}deg, gain {confidence:0.00}x)");
            }
        }

        var split = false;
        var regions = new List<CropRect> { new(0, 0, sheet.Width, sheet.Height) };

        if (_options.SplitSpreadPages)
        {
            var analysis = sheet.Downscale(AnalysisMaxDimension);
            var gutter = SpreadSplitter.FindGutter(
                analysis,
                _options.SplitMinAspectRatio,
                _options.SplitSearchBandPercent,
                _options.SplitMinPageInkShare);

            if (gutter is not null)
            {
                var scaled = Scale(gutter, analysis, sheet);

                if (scaled.LeftEnd >= 8 && sheet.Width - scaled.RightStart >= 8)
                {
                    regions = new List<CropRect>
                    {
                        new(0, 0, scaled.LeftEnd, sheet.Height),
                        new(scaled.RightStart, 0, sheet.Width - scaled.RightStart, sheet.Height)
                    };
                    split = true;
                    notes.Add($"split at x={scaled.LeftEnd}/{scaled.RightStart} ({gutter.Kind}, confidence {gutter.Confidence:0.00})");
                }
                else
                {
                    notes.Add($"fold ignored at x={scaled.LeftEnd}/{scaled.RightStart} (page too thin)");
                }
            }
            else
            {
                notes.Add("kept as a single page (no fold found)");
            }
        }

        var pages = new List<PreprocessedPage>(regions.Count);
        var pageNumber = 1;

        foreach (var region in regions)
        {
            var page = regions.Count == 1 ? sheet : sheet.Crop(region);

            if (_options.NormalizeContrast)
            {
                page = ContrastNormalizer.Stretch(
                    page,
                    _options.ContrastLowPercentile,
                    _options.ContrastHighPercentile,
                    _options.ContrastGamma);
            }

            if (_options.Binarize)
                page = ContrastNormalizer.Binarize(page);

            var (encoded, encodedMime) = ImageEncoder.Encode(page, _options.OutputFormat, _options.OutputQuality);

            pages.Add(new PreprocessedPage
            {
                PageNumber = pageNumber,
                Content = encoded,
                MimeType = encodedMime,
                Width = page.Width,
                Height = page.Height,
                SkewAngleDegrees = skew,
                AppliedRotationDegrees = rotation,
                SplitFromSpread = split,
                BordersCropped = cropped
            });

            pageNumber++;
        }

        _logger.LogInformation(
            "Image pre-processing produced {PageCount} page(s): {Notes}",
            pages.Count, string.Join("; ", notes));

        return new PreprocessedDocument
        {
            Pages = pages,
            WasPreprocessed = true,
            Notes = notes
        };
    }

    /// <summary>True for content that the OCR provider parses itself (multi page PDF).</summary>
    private static bool IsProviderHandled(byte[] content, string mimeType)
    {
        if (mimeType.Contains("pdf", StringComparison.OrdinalIgnoreCase))
            return true;

        // Looks for the "%PDF" magic number.
        return content.Length >= 4
            && content[0] == 0x25
            && content[1] == 0x50
            && content[2] == 0x44
            && content[3] == 0x46;
    }

    /// <summary>Maps a rectangle measured on the analysis copy back to the full resolution sheet.</summary>
    private static CropRect Scale(CropRect rect, GrayImage analysis, GrayImage sheet)
    {
        if (analysis.Width == sheet.Width && analysis.Height == sheet.Height)
            return rect;

        var scaleX = (double)sheet.Width / analysis.Width;
        var scaleY = (double)sheet.Height / analysis.Height;

        var x = Math.Clamp((int)Math.Round(rect.X * scaleX), 0, sheet.Width - 1);
        var y = Math.Clamp((int)Math.Round(rect.Y * scaleY), 0, sheet.Height - 1);
        var width = Math.Clamp((int)Math.Round(rect.Width * scaleX), 1, sheet.Width - x);
        var height = Math.Clamp((int)Math.Round(rect.Height * scaleY), 1, sheet.Height - y);

        return new CropRect(x, y, width, height);
    }

    /// <summary>Maps a fold detected on the analysis copy back to the full resolution sheet.</summary>
    private static (int LeftEnd, int RightStart) Scale(GutterSplit gutter, GrayImage analysis, GrayImage sheet)
    {
        if (analysis.Width == sheet.Width)
            return (gutter.LeftEnd, gutter.RightStart);

        var scale = (double)sheet.Width / analysis.Width;
        var leftEnd = Math.Clamp((int)Math.Round(gutter.LeftEnd * scale), 1, sheet.Width - 1);
        var rightStart = Math.Clamp((int)Math.Round(gutter.RightStart * scale), leftEnd, sheet.Width);

        return (leftEnd, rightStart);
    }
}
