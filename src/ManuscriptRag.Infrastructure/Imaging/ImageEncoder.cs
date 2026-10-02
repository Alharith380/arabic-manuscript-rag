using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>Encodes a processed page back into an image the OCR provider accepts.</summary>
internal static class ImageEncoder
{
    /// <summary>
    /// Encodes <paramref name="image"/> as JPEG (smaller payload, the default) or PNG (lossless).
    /// </summary>
    public static (byte[] Content, string MimeType) Encode(GrayImage image, string format, int quality)
    {
        using var sharp = image.ToImage();
        using var stream = new MemoryStream();

        if (format.Equals("png", StringComparison.OrdinalIgnoreCase))
        {
            sharp.SaveAsPng(stream);
            return (stream.ToArray(), "image/png");
        }

        sharp.SaveAsJpeg(stream, new JpegEncoder { Quality = Math.Clamp(quality, 50, 100) });
        return (stream.ToArray(), "image/jpeg");
    }
}
