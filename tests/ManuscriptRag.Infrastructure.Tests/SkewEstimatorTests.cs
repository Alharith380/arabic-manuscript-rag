using FluentAssertions;
using ManuscriptRag.Infrastructure.Imaging;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

public class SkewEstimatorTests
{
    private const int Width = 320;
    private const int Height = 460;

    [Fact]
    public void Estimate_OnStraightBaselines_ReportsNoTilt()
    {
        var image = BuildPortraitPage();

        var tilt = SkewEstimator.Estimate(image, 8, out var confidence);

        Math.Abs(tilt).Should().BeLessThan(0.35);
        confidence.Should().BeLessThan(1.1);
    }

    [Theory]
    [InlineData(2.5)]
    [InlineData(-3.0)]
    [InlineData(6.0)]
    public void Estimate_OnTiltedBaselines_RecoversTheTilt(double degrees)
    {
        var image = Tilt(BuildPortraitPage(), degrees);

        var tilt = SkewEstimator.Estimate(image, 8, out var confidence);

        tilt.Should().BeApproximately(degrees, 0.6);
        confidence.Should().BeGreaterThan(1.2);
    }

    [Fact]
    public void Estimate_OnABlankSheet_ReportsNoTilt()
    {
        var image = new GrayImage(TestImages.Canvas(Width, Height), Width, Height);

        var tilt = SkewEstimator.Estimate(image, 8, out var confidence);

        tilt.Should().Be(0);
        confidence.Should().Be(1);
    }

    [Fact]
    public void Estimate_ThenCorrecting_LeavesAlmostNoResidualTilt()
    {
        var image = Tilt(BuildPortraitPage(), 4.5);

        var tilt = SkewEstimator.Estimate(image, 8, out _);
        var corrected = PixelRotator.RotateClockwise(image, -tilt);
        var residual = SkewEstimator.Estimate(corrected, 8, out _);

        Math.Abs(residual).Should().BeLessThan(0.5);
    }

    private static GrayImage BuildPortraitPage()
    {
        var pixels = TestImages.Canvas(Width, Height);
        TestImages.AddTextLines(pixels, Width, Height, firstTop: 50, lineSpacing: 46, lineCount: 8, left: 55, right: 265);

        return new GrayImage(pixels, Width, Height);
    }

    private static GrayImage Tilt(GrayImage image, double degrees)
    {
        var pixels = TestImages.RotateClockwise(image.Pixels, image.Width, image.Height, degrees);
        return new GrayImage(pixels, image.Width, image.Height);
    }
}
