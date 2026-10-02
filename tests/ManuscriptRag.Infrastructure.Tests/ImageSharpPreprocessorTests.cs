using System.Text;
using FluentAssertions;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Infrastructure.Imaging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

public class ImageSharpPreprocessorTests
{
    private static ImageSharpPreprocessor Create(ImagePreprocessingOptions? options = null) =>
        new(options ?? new ImagePreprocessingOptions(), NullLogger<ImageSharpPreprocessor>.Instance);

    [Fact]
    public async Task ProcessAsync_OnAPhotographedSpread_ReturnsTwoPages()
    {
        var sheet = TestPages.PhotographedSpread();
        var bytes = TestImages.EncodePng(sheet);

        var result = await Create().ProcessAsync(bytes, "image/png");

        result.WasPreprocessed.Should().BeTrue();
        result.Pages.Should().HaveCount(2);
        result.Pages.Should().OnlyContain(page => page.SplitFromSpread);
        result.Pages.Should().OnlyContain(page => page.BordersCropped);
        result.Pages[0].PageNumber.Should().Be(1);
        result.Pages[1].PageNumber.Should().Be(2);
        result.Pages[0].MimeType.Should().Be("image/jpeg");
        result.Pages[0].Width.Should().BeLessThan(sheet.Width);
        result.Pages[0].Height.Should().BeLessThan(sheet.Height);
        result.Notes.Should().Contain(note => note.Contains("spine shadow"));
    }

    [Fact]
    public async Task ProcessAsync_OnATiltedPage_DeskewsTheOutput()
    {
        var bytes = TestImages.EncodePng(TestPages.PortraitPageTilted(4.5));

        var result = await Create().ProcessAsync(bytes, "image/png");

        var page = result.Pages.Should().ContainSingle().Subject;
        page.SkewAngleDegrees.Should().BeApproximately(4.5, 0.7);
        page.AppliedRotationDegrees.Should().BeApproximately(-4.5, 0.7);

        // The page that reaches the OCR provider has horizontal baselines again.
        var decoded = GrayImage.Load(page.Content, 0);
        var residual = SkewEstimator.Estimate(decoded, 8, out _);
        Math.Abs(residual).Should().BeLessThan(0.8);
    }

    [Fact]
    public async Task ProcessAsync_OnAnUpsideDownPage_TurnsItAround()
    {
        var bytes = TestImages.EncodePng(TestPages.PortraitPageRotated180());

        var result = await Create().ProcessAsync(bytes, "image/png");

        var page = result.Pages.Should().ContainSingle().Subject;
        Math.Abs(page.AppliedRotationDegrees).Should().BeApproximately(180, 2);

        var decoded = GrayImage.Load(page.Content, 0);
        OrientationDetector
            .FlipEvidence(decoded, OtsuThreshold.Compute(decoded.Pixels))
            .Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task ProcessAsync_OnAPageScannedSideways_ReturnsAnUprightPage()
    {
        var bytes = TestImages.EncodePng(TestPages.PortraitPageSideways());

        var result = await Create().ProcessAsync(bytes, "image/png");

        var page = result.Pages.Should().ContainSingle().Subject;
        page.AppliedRotationDegrees.Should().BeApproximately(270, 1);
        page.Height.Should().BeGreaterThan(page.Width);
    }

    [Fact]
    public async Task ProcessAsync_KeepsMarginaliaInsideTheCrop()
    {
        var bytes = TestImages.EncodePng(TestPages.PageWithMarginalNote());

        var result = await Create().ProcessAsync(bytes, "image/png");

        var page = result.Pages.Should().ContainSingle().Subject;
        page.BordersCropped.Should().BeTrue();

        var decoded = GrayImage.Load(page.Content, 0);
        HasInkInFirstColumns(decoded, 0.08).Should().BeTrue();
    }

    [Fact]
    public async Task ProcessAsync_WhenDisabled_ForwardsTheOriginalBytes()
    {
        var bytes = TestImages.EncodePng(TestPages.PhotographedSpread());

        var result = await Create(new ImagePreprocessingOptions { Enabled = false })
            .ProcessAsync(bytes, "image/png");

        result.WasPreprocessed.Should().BeFalse();
        result.Pages.Should().ContainSingle();
        result.Pages[0].Content.Should().Equal(bytes);
    }

    [Fact]
    public async Task ProcessAsync_ForAPdf_ForwardsTheOriginalBytes()
    {
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.4 minimal document");

        var result = await Create().ProcessAsync(bytes, "application/pdf");

        result.WasPreprocessed.Should().BeFalse();
        result.Pages.Should().ContainSingle();
        result.Pages[0].Content.Should().Equal(bytes);
    }

    [Fact]
    public async Task ProcessAsync_ForAnUnreadableImage_ForwardsTheOriginalBytesWithoutThrowing()
    {
        var bytes = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };

        var result = await Create().ProcessAsync(bytes, "image/png");

        result.WasPreprocessed.Should().BeFalse();
        result.Pages[0].Content.Should().Equal(bytes);
    }

    [Fact]
    public async Task ProcessAsync_WithBinarizeEnabled_ProducesPureBlackAndWhite()
    {
        var bytes = TestImages.EncodePng(TestPages.PortraitPage());

        var result = await Create(new ImagePreprocessingOptions
        {
            Binarize = true,
            OutputFormat = "png"
        }).ProcessAsync(bytes, "image/png");

        var decoded = GrayImage.Load(result.Pages[0].Content, 0);
        decoded.Pixels.Should().OnlyContain(value => value == 0 || value == 255);
    }

    [Fact]
    public async Task ProcessAsync_RespectsMaxDimension()
    {
        var bytes = TestImages.EncodePng(TestPages.PortraitPage(1200, 1600));

        var result = await Create(new ImagePreprocessingOptions
        {
            MaxDimension = 600,
            AutoOrient = false,
            CropBorders = false,
            Deskew = false,
            SplitSpreadPages = false,
            NormalizeContrast = false
        }).ProcessAsync(bytes, "image/png");

        var page = result.Pages.Should().ContainSingle().Subject;
        Math.Max(page.Width, page.Height).Should().BeLessThanOrEqualTo(600);
    }

    private static bool HasInkInFirstColumns(GrayImage image, double fraction)
    {
        var columns = Math.Max(1, (int)Math.Round(image.Width * fraction));
        var threshold = OtsuThreshold.Compute(image.Pixels);

        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < columns; x++)
            {
                if (image[x, y] < threshold)
                    return true;
            }
        }

        return false;
    }
}
