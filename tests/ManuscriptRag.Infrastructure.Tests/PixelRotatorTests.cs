using FluentAssertions;
using ManuscriptRag.Infrastructure.Imaging;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

public class PixelRotatorTests
{
    [Fact]
    public void Rotate90Clockwise_MapsTheCornersAsExpected()
    {
        // 2 columns x 3 rows:
        //  1 2
        //  3 4
        //  5 6
        var image = new GrayImage(new byte[] { 1, 2, 3, 4, 5, 6 }, 2, 3);

        var rotated = image.Rotate90Clockwise();

        rotated.Width.Should().Be(3);
        rotated.Height.Should().Be(2);

        //  5 3 1
        //  6 4 2
        rotated.Pixels.Should().Equal(5, 3, 1, 6, 4, 2);
    }

    [Fact]
    public void RotateClockwise_ByZero_ReturnsTheSameBuffer()
    {
        var image = new GrayImage(new byte[] { 1, 2, 3, 4 }, 2, 2);

        PixelRotator.RotateClockwise(image, 0).Should().BeSameAs(image);
    }

    [Fact]
    public void RotateClockwise_By90_AgreesWithTheTransposeOnASquareCanvas()
    {
        const int size = 48;
        var pixels = new byte[size * size];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                pixels[(y * size) + x] = (byte)(20 + (((x * 7) + (y * 13)) % 200));
            }
        }

        var image = new GrayImage(pixels, size, size);

        // On a square canvas the centre based rotation is exactly the transpose, which makes the
        // two independent implementations comparable.
        var expected = image.Rotate90Clockwise();
        var rotated = PixelRotator.RotateClockwise(image, 90);

        rotated.Pixels.Should().Equal(expected.Pixels);
    }

    [Fact]
    public void RotateClockwise_By360_RestoresTheOriginalOrientation()
    {
        const int width = 30;
        const int height = 40;
        var pixels = new byte[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[(y * width) + x] = (byte)(30 + (((x * 5) + (y * 3)) % 180));
            }
        }

        var image = new GrayImage(pixels, width, height);
        var rotated = PixelRotator.RotateClockwise(image, 360);

        for (var y = 1; y < height - 1; y++)
        {
            for (var x = 1; x < width - 1; x++)
            {
                rotated[x, y].Should().BeInRange(
                    (byte)Math.Max(0, image[x, y] - 2),
                    (byte)Math.Min(255, image[x, y] + 2),
                    "a full turn must not change the page content");
            }
        }
    }

    [Fact]
    public void RotateClockwise_FillsTheCornersWithTheBackground()
    {
        var pixels = TestImages.Canvas(40, 40, TestImages.Ink);
        var image = new GrayImage(pixels, 40, 40);

        var rotated = PixelRotator.RotateClockwise(image, 30, TestImages.Paper);

        rotated[0, 0].Should().Be(TestImages.Paper);
        rotated[39, 0].Should().Be(TestImages.Paper);
        rotated[20, 20].Should().Be(TestImages.Ink);
    }
}
