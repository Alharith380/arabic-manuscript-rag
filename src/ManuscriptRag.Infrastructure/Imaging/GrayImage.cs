using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Raw 8 bit grayscale buffer (one byte per pixel, row major, y growing downwards).
///
/// Every pre-processing step works on this buffer instead of on ImageSharp images, which keeps
/// the algorithms allocation light, independent from the encoder and directly unit-testable.
/// </summary>
internal sealed class GrayImage
{
    public GrayImage(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);

        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (pixels.Length != width * height)
            throw new ArgumentException("Pixel buffer does not match the given dimensions.", nameof(pixels));

        Pixels = pixels;
        Width = width;
        Height = height;
    }

    public byte[] Pixels { get; }

    public int Width { get; }

    public int Height { get; }

    public byte this[int x, int y] => Pixels[(y * Width) + x];

    /// <summary>
    /// Decodes <paramref name="encoded"/> into grayscale. Colour input is converted to luminance,
    /// which is what the analysis steps and the OCR provider both want.
    /// </summary>
    /// <param name="maxDimension">Longest side of the result; 0 or less keeps the original size.</param>
    public static GrayImage Load(byte[] encoded, int maxDimension)
    {
        using var image = Image.Load<L8>(encoded);

        if (maxDimension > 0 && Math.Max(image.Width, image.Height) > maxDimension)
        {
            var scale = (double)maxDimension / Math.Max(image.Width, image.Height);
            var target = new Size(
                Math.Max(1, (int)Math.Round(image.Width * scale)),
                Math.Max(1, (int)Math.Round(image.Height * scale)));

            image.Mutate(context => context.Resize(new ResizeOptions
            {
                Size = target,
                Mode = ResizeMode.Max
            }));
        }

        return FromImage(image);
    }

    /// <summary>Copies an ImageSharp image into a plain buffer.</summary>
    public static GrayImage FromImage(Image<L8> image)
    {
        var width = image.Width;
        var height = image.Height;
        var buffer = new byte[width * height];

        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var offset = y * width;

                for (var x = 0; x < width; x++)
                {
                    buffer[offset + x] = row[x].PackedValue;
                }
            }
        });

        return new GrayImage(buffer, width, height);
    }

    /// <summary>Creates an ImageSharp image over the current buffer.</summary>
    public Image<L8> ToImage() => Image.LoadPixelData<L8>(Pixels, Width, Height);

    /// <summary>
    /// Nearest neighbour downscale used for the cheap analysis passes (skew, orientation, gutter,
    /// content box). Coordinates measured on the analysis image are scaled back to the full
    /// resolution image, so no precision relevant to OCR is lost.
    /// </summary>
    public GrayImage Downscale(int maxDimension)
    {
        var longest = Math.Max(Width, Height);
        if (maxDimension <= 0 || longest <= maxDimension)
            return this;

        var scale = (double)maxDimension / longest;
        var width = Math.Max(1, (int)Math.Round(Width * scale));
        var height = Math.Max(1, (int)Math.Round(Height * scale));
        var buffer = new byte[width * height];

        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Min(Height - 1, (int)(y / scale));
            var sourceOffset = sourceY * Width;
            var targetOffset = y * width;

            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Min(Width - 1, (int)(x / scale));
                buffer[targetOffset + x] = Pixels[sourceOffset + sourceX];
            }
        }

        return new GrayImage(buffer, width, height);
    }

    /// <summary>Crops the rectangle, clamping it to the image bounds.</summary>
    public GrayImage Crop(CropRect rect)
    {
        var x = Math.Clamp(rect.X, 0, Width - 1);
        var y = Math.Clamp(rect.Y, 0, Height - 1);
        var width = Math.Clamp(rect.Width, 1, Width - x);
        var height = Math.Clamp(rect.Height, 1, Height - y);

        if (x == 0 && y == 0 && width == Width && height == Height)
            return this;

        var buffer = new byte[width * height];

        for (var row = 0; row < height; row++)
        {
            Array.Copy(Pixels, ((y + row) * Width) + x, buffer, row * width, width);
        }

        return new GrayImage(buffer, width, height);
    }

    /// <summary>Rotates the buffer 90 degrees clockwise (no canvas growth: the sides are swapped).</summary>
    public GrayImage Rotate90Clockwise()
    {
        var buffer = new byte[Pixels.Length];

        for (var v = 0; v < Height; v++)
        {
            var sourceOffset = v * Width;

            for (var u = 0; u < Width; u++)
            {
                buffer[(u * Height) + (Height - 1 - v)] = Pixels[sourceOffset + u];
            }
        }

        return new GrayImage(buffer, Height, Width);
    }
}

/// <summary>Axis aligned rectangle inside a <see cref="GrayImage"/>.</summary>
internal readonly record struct CropRect(int X, int Y, int Width, int Height)
{
    /// <summary>Share of <paramref name="image"/> covered by this rectangle (0..1).</summary>
    public double AreaRatioOf(GrayImage image) =>
        (double)Width * Height / (image.Width * (double)image.Height);
}
