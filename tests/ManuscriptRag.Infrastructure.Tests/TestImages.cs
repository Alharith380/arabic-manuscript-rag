using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace ManuscriptRag.Infrastructure.Tests;

/// <summary>
/// Builds synthetic sheets (light paper, dark ink) so the imaging steps can be tested
/// deterministically, without binary fixtures and without a real scanner.
/// </summary>
internal static class TestImages
{
    public const byte Paper = 235;
    public const byte Ink = 45;
    public const byte Shadow = 20;

    /// <summary>Uniform canvas.</summary>
    public static byte[] Canvas(int width, int height, byte background = Paper)
    {
        var pixels = new byte[width * height];
        Array.Fill(pixels, background);
        return pixels;
    }

    public static void Fill(byte[] pixels, int width, int height, int x, int y, int w, int h, byte value)
    {
        for (var row = y; row < y + h; row++)
        {
            for (var column = x; column < x + w; column++)
            {
                SetPixel(pixels, width, height, column, row, value);
            }
        }
    }

    public static void SetPixel(byte[] pixels, int width, int height, int x, int y, byte value)
    {
        if (x >= 0 && x < width && y >= 0 && y < height)
            pixels[(y * width) + x] = value;
    }

    /// <summary>
    /// Draws horizontal "text" lines: a dense lower band (letter bodies sitting on the baseline)
    /// and a light scatter of thin strokes above it (ascenders). The density difference inside a
    /// line is the signal the orientation flip test relies on, and the per line scatter keeps the
    /// vertical projection flat, exactly like real text.
    /// </summary>
    public static void AddTextLines(
        byte[] pixels,
        int width,
        int height,
        int firstTop,
        int lineSpacing,
        int lineCount,
        int left,
        int right)
    {
        var bodyHeight = Math.Max(3, lineSpacing / 5);
        var inkHeight = Math.Max(bodyHeight + 6, (int)Math.Round(lineSpacing * 0.65));

        for (var line = 0; line < lineCount; line++)
        {
            var top = firstTop + (line * lineSpacing);
            var bodyTop = top + inkHeight - bodyHeight;
            Fill(pixels, width, height, left, bodyTop, right - left + 1, bodyHeight, Ink);

            // Strokes move from line to line, so a column is not consistently inked.
            var offset = (line * 7) % 9;

            for (var row = top; row < bodyTop; row++)
            {
                for (var column = left; column <= right; column++)
                {
                    if ((column - left + offset) % 9 < 2)
                        SetPixel(pixels, width, height, column, row, Ink);
                }
            }
        }
    }

    /// <summary>Rotates the buffer 90 degrees clockwise, swapping the canvas sides.</summary>
    public static (byte[] Pixels, int Width, int Height) Rotate90Clockwise(byte[] pixels, int width, int height)
    {
        var output = new byte[pixels.Length];
        var outWidth = height;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                output[(x * outWidth) + (height - 1 - y)] = pixels[(y * width) + x];
            }
        }

        return (output, height, width);
    }

    /// <summary>
    /// Rotates the content clockwise around the centre by scattering every source pixel to its
    /// destination. Deliberately a different implementation from the production gather mapping.
    /// </summary>
    public static byte[] RotateClockwise(
        byte[] pixels,
        int width,
        int height,
        double degrees,
        byte background = Paper)
    {
        var radians = degrees * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        var centerX = (width - 1) / 2.0;
        var centerY = (height - 1) / 2.0;
        var output = new byte[pixels.Length];
        Array.Fill(output, background);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var dx = x - centerX;
                var dy = y - centerY;
                var targetX = (int)Math.Round(centerX + (dx * cos) - (dy * sin));
                var targetY = (int)Math.Round(centerY + (dx * sin) + (dy * cos));

                SetPixel(output, width, height, targetX, targetY, pixels[(y * width) + x]);
            }
        }

        return output;
    }

    /// <summary>Encodes raw grayscale pixels as PNG, the format the preprocessor has to decode.</summary>
    public static byte[] EncodePng(byte[] pixels, int width, int height)
    {
        using var image = Image.LoadPixelData<L8>(pixels, width, height);
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    /// <summary>Encodes a built sheet as PNG.</summary>
    public static byte[] EncodePng(ManuscriptRag.Infrastructure.Imaging.GrayImage sheet) =>
        EncodePng(sheet.Pixels, sheet.Width, sheet.Height);
}
