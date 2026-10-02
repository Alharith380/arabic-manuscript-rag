namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Prepares the pixels for OCR: pulls the faded ink of old paper away from the paper tone and
/// optionally binarises clean printed pages.
/// </summary>
internal static class ContrastNormalizer
{
    /// <summary>
    /// Percentile based contrast stretch: the <paramref name="lowPercentile"/> percentile of the
    /// histogram is mapped to black and the <paramref name="highPercentile"/> percentile to white,
    /// so yellowed paper becomes white and grey ink becomes black without clipping the strokes.
    /// </summary>
    /// <param name="gamma">Values above 1 brighten midtones (faded ink on dark paper), 1 keeps the plain stretch.</param>
    public static GrayImage Stretch(GrayImage image, double lowPercentile, double highPercentile, double gamma)
    {
        var histogram = BuildHistogram(image.Pixels);
        var total = image.Pixels.Length;

        var lowTarget = total * Math.Clamp(lowPercentile, 0, 45) / 100.0;
        var highTarget = total * Math.Clamp(highPercentile, 55, 100) / 100.0;

        var low = FindPercentile(histogram, lowTarget);
        var high = FindPercentile(histogram, highTarget);

        // Flat image (blank sheet, uniform shadow): stretching would only amplify noise.
        if (high - low < 24)
            return image;

        var inverseGamma = gamma <= 0 ? 1.0 : 1.0 / Math.Clamp(gamma, 0.1, 5.0);
        var lut = new byte[256];

        for (var value = 0; value < 256; value++)
        {
            var normalized = (value - low) * 255.0 / (high - low);
            var clamped = Math.Clamp(normalized, 0, 255) / 255.0;
            lut[value] = (byte)Math.Clamp(Math.Round(Math.Pow(clamped, inverseGamma) * 255.0), 0, 255);
        }

        return Apply(image, lut);
    }

    /// <summary>Hard binarisation with Otsu's threshold: pure black ink on pure white paper.</summary>
    public static GrayImage Binarize(GrayImage image)
    {
        var threshold = OtsuThreshold.Compute(image.Pixels);
        var output = new byte[image.Pixels.Length];
        var pixels = image.Pixels;

        for (var i = 0; i < pixels.Length; i++)
        {
            output[i] = pixels[i] <= threshold ? (byte)0 : (byte)255;
        }

        return new GrayImage(output, image.Width, image.Height);
    }

    private static int[] BuildHistogram(byte[] pixels)
    {
        var histogram = new int[256];

        foreach (var pixel in pixels)
        {
            histogram[pixel]++;
        }

        return histogram;
    }

    private static int FindPercentile(int[] histogram, double target)
    {
        double accumulated = 0;

        for (var value = 0; value < histogram.Length; value++)
        {
            accumulated += histogram[value];

            if (accumulated >= target)
                return value;
        }

        return histogram.Length - 1;
    }

    private static GrayImage Apply(GrayImage image, byte[] lut)
    {
        var output = new byte[image.Pixels.Length];
        var pixels = image.Pixels;

        for (var i = 0; i < pixels.Length; i++)
        {
            output[i] = lut[pixels[i]];
        }

        return new GrayImage(output, image.Width, image.Height);
    }
}
