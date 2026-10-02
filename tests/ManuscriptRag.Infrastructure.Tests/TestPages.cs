using ManuscriptRag.Infrastructure.Imaging;

namespace ManuscriptRag.Infrastructure.Tests;

/// <summary>
/// The sample sheets every imaging test builds from: a portrait manuscript page, an open book
/// photographed as one sheet (spine shadow), a scanned open book (light gutter), a wide page
/// without a fold and an old print with a frame on top of a black scanner background.
/// </summary>
internal static class TestPages
{
    public static GrayImage PortraitPage(int width = 320, int height = 460)
    {
        var pixels = TestImages.Canvas(width, height);
        TestImages.AddTextLines(pixels, width, height, firstTop: 50, lineSpacing: 46, lineCount: 8, left: 55, right: 265);

        return new GrayImage(pixels, width, height);
    }

    public static GrayImage PortraitPageTilted(double degrees)
    {
        var page = PortraitPage();
        var pixels = TestImages.RotateClockwise(page.Pixels, page.Width, page.Height, degrees);

        return new GrayImage(pixels, page.Width, page.Height);
    }

    public static GrayImage PortraitPageRotated180()
    {
        var page = PortraitPage();
        var pixels = TestImages.RotateClockwise(page.Pixels, page.Width, page.Height, 180);

        return new GrayImage(pixels, page.Width, page.Height);
    }

    public static GrayImage PortraitPageSideways()
    {
        var page = PortraitPage();
        var (pixels, width, height) = TestImages.Rotate90Clockwise(page.Pixels, page.Width, page.Height);

        return new GrayImage(pixels, width, height);
    }

    /// <summary>Page with main text plus a note in the left margin, which must survive the crop.</summary>
    public static GrayImage PageWithMarginalNote()
    {
        const int width = 300;
        const int height = 400;
        var pixels = TestImages.Canvas(width, height);

        TestImages.AddTextLines(pixels, width, height, firstTop: 60, lineSpacing: 46, lineCount: 6, left: 90, right: 270);
        TestImages.AddTextLines(pixels, width, height, firstTop: 150, lineSpacing: 40, lineCount: 3, left: 25, right: 70);

        return new GrayImage(pixels, width, height);
    }

    /// <summary>Open book photographed as one sheet: the fold shows as a thin dark spine shadow.</summary>
    public static GrayImage PhotographedSpread()
    {
        const int width = 480;
        const int height = 300;
        var pixels = TestImages.Canvas(width, height);

        TestImages.AddTextLines(pixels, width, height, firstTop: 40, lineSpacing: 46, lineCount: 5, left: 45, right: 215);
        TestImages.AddTextLines(pixels, width, height, firstTop: 40, lineSpacing: 46, lineCount: 5, left: 265, right: 435);
        TestImages.Fill(pixels, width, height, 236, 30, 8, 241, TestImages.Shadow);

        return new GrayImage(pixels, width, height);
    }

    /// <summary>Scanned open book: the two pages meet on a narrow light seam instead of a shadow.</summary>
    public static GrayImage ScannedSpreadWithLightGutter()
    {
        const int width = 480;
        const int height = 300;
        var pixels = TestImages.Canvas(width, height);

        TestImages.AddTextLines(pixels, width, height, firstTop: 40, lineSpacing: 46, lineCount: 5, left: 45, right: 230);
        TestImages.AddTextLines(pixels, width, height, firstTop: 40, lineSpacing: 46, lineCount: 5, left: 246, right: 435);

        return new GrayImage(pixels, width, height);
    }

    /// <summary>Wide single page: no fold, so it must not be split.</summary>
    public static GrayImage WidePageWithoutFold()
    {
        const int width = 480;
        const int height = 300;
        var pixels = TestImages.Canvas(width, height);

        TestImages.AddTextLines(pixels, width, height, firstTop: 40, lineSpacing: 46, lineCount: 5, left: 45, right: 435);

        return new GrayImage(pixels, width, height);
    }

    /// <summary>Old print with a frame rule on a black scanner background, plus text inside.</summary>
    public static GrayImage FramedPrintOnScannerBackground()
    {
        const int width = 300;
        const int height = 400;
        var pixels = TestImages.Canvas(width, height);

        // Black scanner background all around.
        TestImages.Fill(pixels, width, height, 0, 0, width, 40, TestImages.Shadow);
        TestImages.Fill(pixels, width, height, 0, 360, width, 40, TestImages.Shadow);
        TestImages.Fill(pixels, width, height, 0, 0, 40, height, TestImages.Shadow);
        TestImages.Fill(pixels, width, height, 260, 0, 40, height, TestImages.Shadow);

        // Printed frame rule.
        TestImages.Fill(pixels, width, height, 60, 70, 180, 6, TestImages.Ink);
        TestImages.Fill(pixels, width, height, 60, 324, 180, 6, TestImages.Ink);
        TestImages.Fill(pixels, width, height, 60, 70, 6, 260, TestImages.Ink);
        TestImages.Fill(pixels, width, height, 234, 70, 6, 260, TestImages.Ink);

        TestImages.AddTextLines(pixels, width, height, firstTop: 100, lineSpacing: 46, lineCount: 5, left: 80, right: 220);

        return new GrayImage(pixels, width, height);
    }
}
