using FluentAssertions;
using ManuscriptRag.Infrastructure.Imaging;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

public class ContentCropperTests
{
    [Fact]
    public void FindContentBox_OnAFramedPrint_RemovesScannerBackgroundAndFrame()
    {
        var sheet = TestPages.FramedPrintOnScannerBackground();

        var box = ContentCropper.FindContentBox(sheet, paddingPercent: 0, minInkRatio: 0.004);

        box.Should().NotBeNull();
        var rect = box!.Value;

        // Black scanner background (0..39) and the printed frame rule (60..65, 70..75) are gone.
        rect.X.Should().BeInRange(66, 70);
        rect.Y.Should().BeInRange(76, 80);

        // The text inside the frame is kept.
        (rect.X + rect.Width).Should().BeGreaterThanOrEqualTo(220);
        (rect.Y + rect.Height).Should().BeGreaterThanOrEqualTo(314);
    }

    [Fact]
    public void FindContentBox_KeepsMarginalia()
    {
        var sheet = TestPages.PageWithMarginalNote();

        var box = ContentCropper.FindContentBox(sheet, paddingPercent: 0, minInkRatio: 0.004);

        box.Should().NotBeNull();
        var rect = box!.Value;

        // The note in the margin defines the left edge, so it stays inside the crop.
        rect.X.Should().BeLessThanOrEqualTo(27);
        (rect.X + rect.Width).Should().BeGreaterThanOrEqualTo(268);
    }

    [Fact]
    public void FindContentBox_OnABlankSheet_ReturnsNull()
    {
        var sheet = new GrayImage(TestImages.Canvas(200, 300), 200, 300);

        ContentCropper.FindContentBox(sheet, 1.5, 0.004).Should().BeNull();
    }

    [Fact]
    public void FindContentBox_WithPadding_KeepsAMarginAroundTheContent()
    {
        var sheet = TestPages.PageWithMarginalNote();

        var withoutPadding = ContentCropper.FindContentBox(sheet, 0, 0.004)!.Value;
        var withPadding = ContentCropper.FindContentBox(sheet, 3, 0.004)!.Value;

        withPadding.X.Should().BeLessThan(withoutPadding.X);
        withPadding.Y.Should().BeLessThan(withoutPadding.Y);
        withPadding.Width.Should().BeGreaterThan(withoutPadding.Width);
        withPadding.Height.Should().BeGreaterThan(withoutPadding.Height);
    }
}
