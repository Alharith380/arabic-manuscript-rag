using FluentAssertions;
using ManuscriptRag.Infrastructure.Imaging;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

public class OrientationDetectorTests
{
    private const double TransposeRatio = 1.5;
    private const double FlipMargin = 0.06;

    [Fact]
    public void Detect_OnAnUprightPage_KeepsTheOrientation()
    {
        var page = TestPages.PortraitPage();

        var orientation = OrientationDetector.Detect(page, TransposeRatio, FlipMargin);

        orientation.Degrees.Should().Be(0);
        orientation.FlipEvidence.Should().BeGreaterThan(FlipMargin);
    }

    [Fact]
    public void Detect_OnAnUpsideDownPage_ReturnsOneEighty()
    {
        var page = TestPages.PortraitPageRotated180();

        var orientation = OrientationDetector.Detect(page, TransposeRatio, FlipMargin);

        orientation.Degrees.Should().Be(180);
        orientation.FlipEvidence.Should().BeLessThan(-FlipMargin);
    }

    [Fact]
    public void Detect_OnAPageScannedSideways_TurnsItBackToPortrait()
    {
        var sideways = TestPages.PortraitPageSideways();

        var orientation = OrientationDetector.Detect(sideways, TransposeRatio, FlipMargin);

        // 270 degrees clockwise undoes a page that was turned 90 degrees clockwise.
        orientation.Degrees.Should().Be(270);

        var restored = PixelRotator.RotateClockwise(sideways, 270);
        OrientationDetector
            .FlipEvidence(restored, OtsuThreshold.Compute(restored.Pixels))
            .Should().BeGreaterThan(FlipMargin);
    }

    [Fact]
    public void Detect_OnAWideSinglePage_DoesNotTranspose()
    {
        var page = TestPages.WidePageWithoutFold();

        var orientation = OrientationDetector.Detect(page, TransposeRatio, FlipMargin);

        orientation.Degrees.Should().Be(0);
    }

    [Fact]
    public void Detect_OnATinyImage_KeepsTheOrientation()
    {
        var page = new GrayImage(TestImages.Canvas(16, 16), 16, 16);

        OrientationDetector.Detect(page, TransposeRatio, FlipMargin).Degrees.Should().Be(0);
    }
}
