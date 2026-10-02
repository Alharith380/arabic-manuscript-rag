using FluentAssertions;
using ManuscriptRag.Infrastructure.Imaging;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

public class SpreadSplitterTests
{
    private const double MinAspectRatio = 1.3;
    private const double BandPercent = 12;
    private const double MinPageInkShare = 0.15;

    [Fact]
    public void FindGutter_OnAPhotographedSpread_FindsTheSpineShadow()
    {
        var sheet = TestPages.PhotographedSpread();

        var gutter = SpreadSplitter.FindGutter(sheet, MinAspectRatio, BandPercent, MinPageInkShare);

        gutter.Should().NotBeNull();
        gutter!.Kind.Should().Be("spine shadow");
        gutter.LeftEnd.Should().BeInRange(232, 240);
        gutter.RightStart.Should().BeInRange(240, 248);
        gutter.Confidence.Should().BeGreaterThan(0.6);
    }

    [Fact]
    public void FindGutter_OnAScannedSpread_FindsTheLightGutter()
    {
        var sheet = TestPages.ScannedSpreadWithLightGutter();

        var gutter = SpreadSplitter.FindGutter(sheet, MinAspectRatio, BandPercent, MinPageInkShare);

        gutter.Should().NotBeNull();
        gutter!.Kind.Should().Be("light gutter");
        gutter.LeftEnd.Should().BeInRange(220, 240);
        gutter.RightStart.Should().BeInRange(240, 260);
    }

    [Fact]
    public void FindGutter_OnAPortraitPage_ReturnsNull()
    {
        SpreadSplitter
            .FindGutter(TestPages.PortraitPage(), MinAspectRatio, BandPercent, MinPageInkShare)
            .Should().BeNull();
    }

    [Fact]
    public void FindGutter_OnAWideSinglePageWithoutFold_ReturnsNull()
    {
        SpreadSplitter
            .FindGutter(TestPages.WidePageWithoutFold(), MinAspectRatio, BandPercent, MinPageInkShare)
            .Should().BeNull();
    }

    [Fact]
    public void FindGutter_WhenAHalfCarriesNoInk_ReturnsNull()
    {
        // Fold present, but the right "page" is blank: splitting would only produce an empty page.
        const int width = 480;
        const int height = 300;
        var pixels = TestImages.Canvas(width, height);
        TestImages.AddTextLines(pixels, width, height, firstTop: 40, lineSpacing: 46, lineCount: 5, left: 45, right: 215);
        TestImages.Fill(pixels, width, height, 236, 30, 8, 241, TestImages.Shadow);
        var sheet = new GrayImage(pixels, width, height);

        SpreadSplitter
            .FindGutter(sheet, MinAspectRatio, BandPercent, MinPageInkShare)
            .Should().BeNull();
    }
}
