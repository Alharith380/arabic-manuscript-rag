namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Horizontal and vertical ink projections, the shared building block of the orientation,
/// deskew, crop and spread detection steps.
/// </summary>
internal static class ProjectionProfile
{
    /// <summary>Number of dark pixels per row.</summary>
    public static int[] RowInkCounts(GrayImage image, byte threshold)
    {
        var counts = new int[image.Height];
        var pixels = image.Pixels;
        var width = image.Width;

        for (var y = 0; y < image.Height; y++)
        {
            var offset = y * width;
            var count = 0;

            for (var x = 0; x < width; x++)
            {
                if (pixels[offset + x] < threshold)
                    count++;
            }

            counts[y] = count;
        }

        return counts;
    }

    /// <summary>Number of dark pixels per column.</summary>
    public static int[] ColumnInkCounts(GrayImage image, byte threshold)
    {
        var counts = new int[image.Width];
        var pixels = image.Pixels;
        var width = image.Width;

        for (var y = 0; y < image.Height; y++)
        {
            var offset = y * width;

            for (var x = 0; x < width; x++)
            {
                if (pixels[offset + x] < threshold)
                    counts[x]++;
            }
        }

        return counts;
    }

    /// <summary>
    /// Sum of the squared differences between neighbouring profile entries.
    ///
    /// Text lines give a profile with sharp, regular peaks (ink row, blank row, ink row, ...),
    /// so this value is maximal when the baselines are horizontal and minimal when the ink is
    /// smeared evenly across the rows. Using differences rather than the raw variance removes the
    /// bias that a sheared projection (more rows, smaller peaks) would otherwise introduce.
    /// </summary>
    public static double AdjacentDifferenceEnergy(ReadOnlySpan<int> profile)
    {
        var energy = 0.0;

        for (var i = 1; i < profile.Length; i++)
        {
            var delta = profile[i] - profile[i - 1];
            energy += (double)delta * delta;
        }

        return energy;
    }

    public static double Variance(ReadOnlySpan<int> profile)
    {
        if (profile.Length == 0)
            return 0;

        double mean = 0;
        foreach (var value in profile)
        {
            mean += value;
        }

        mean /= profile.Length;

        double variance = 0;
        foreach (var value in profile)
        {
            var delta = value - mean;
            variance += delta * delta;
        }

        return variance / profile.Length;
    }

    public static double Median(int[] values)
    {
        if (values.Length == 0)
            return 0;

        var copy = (int[])values.Clone();
        Array.Sort(copy);
        return copy[copy.Length / 2];
    }

    /// <summary>Centred moving average with the given window radius.</summary>
    public static double[] MovingAverage(IReadOnlyList<double> values, int radius)
    {
        var result = new double[values.Count];
        if (radius <= 0)
        {
            for (var i = 0; i < values.Count; i++)
            {
                result[i] = values[i];
            }

            return result;
        }

        for (var i = 0; i < values.Count; i++)
        {
            var from = Math.Max(0, i - radius);
            var to = Math.Min(values.Count - 1, i + radius);
            double sum = 0;

            for (var j = from; j <= to; j++)
            {
                sum += values[j];
            }

            result[i] = sum / (to - from + 1);
        }

        return result;
    }
}
