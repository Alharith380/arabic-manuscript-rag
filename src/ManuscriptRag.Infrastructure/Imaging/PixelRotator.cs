namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Rotates a grayscale buffer by an arbitrary angle around its centre.
///
/// The canvas is not grown: the corners that leave the frame become background. On the small
/// angles used for deskew (a few degrees) that is cheaper than growing the canvas and keeps the
/// page geometry that the OCR provider expects (same pixels per millimetre).
/// </summary>
internal static class PixelRotator
{
    /// <summary>
    /// Rotates the content clockwise (screen coordinates) by <paramref name="degrees"/>.
    /// </summary>
    public static GrayImage RotateClockwise(GrayImage image, double degrees, byte background = 255)
    {
        if (Math.Abs(degrees) < 1e-6)
            return image;

        if (image.Width < 2 || image.Height < 2)
            return image;

        var radians = degrees * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        var centerX = (image.Width - 1) / 2.0;
        var centerY = (image.Height - 1) / 2.0;
        var output = new byte[image.Pixels.Length];

        for (var y = 0; y < image.Height; y++)
        {
            var dy = y - centerY;
            var offset = y * image.Width;

            for (var x = 0; x < image.Width; x++)
            {
                var dx = x - centerX;

                // Inverse mapping of the clockwise content rotation.
                var sourceX = centerX + (dx * cos) + (dy * sin);
                var sourceY = centerY - (dx * sin) + (dy * cos);

                output[offset + x] = SampleBilinear(image, sourceX, sourceY, background);
            }
        }

        return new GrayImage(output, image.Width, image.Height);
    }

    private static byte SampleBilinear(GrayImage image, double x, double y, byte background)
    {
        // A quarter pixel of slack: sub pixel rounding at the borders must not turn a valid pixel
        // into background (which would punch white holes into the page).
        const double Tolerance = 0.5;

        if (x < -Tolerance || y < -Tolerance
            || x > image.Width - 1 + Tolerance || y > image.Height - 1 + Tolerance)
        {
            return background;
        }

        x = Math.Clamp(x, 0, image.Width - 1);
        y = Math.Clamp(y, 0, image.Height - 1);

        var x0 = Math.Min((int)x, image.Width - 2);
        var y0 = Math.Min((int)y, image.Height - 2);
        var fx = x - x0;
        var fy = y - y0;

        var topLeft = image[x0, y0];
        var topRight = image[x0 + 1, y0];
        var bottomLeft = image[x0, y0 + 1];
        var bottomRight = image[x0 + 1, y0 + 1];

        var top = (topLeft * (1 - fx)) + (topRight * fx);
        var bottom = (bottomLeft * (1 - fx)) + (bottomRight * fx);
        var value = (top * (1 - fy)) + (bottom * fy);

        return (byte)Math.Clamp(Math.Round(value), 0, 255);
    }
}
