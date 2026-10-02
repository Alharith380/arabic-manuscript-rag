namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Otsu's method: the intensity threshold that best separates the (light) paper from the (dark)
/// ink. Used by every analysis step instead of a hard coded threshold, so underexposed photos of
/// old paper and clean modern scans are handled by the same code.
/// </summary>
internal static class OtsuThreshold
{
    public static byte Compute(ReadOnlySpan<byte> pixels)
    {
        if (pixels.IsEmpty)
            return 127;

        Span<int> histogram = stackalloc int[256];
        foreach (var pixel in pixels)
        {
            histogram[pixel]++;
        }

        var total = pixels.Length;
        double sum = 0;
        for (var value = 0; value < 256; value++)
        {
            sum += (double)value * histogram[value];
        }

        var weightBackground = 0;
        double sumBackground = 0;
        double bestVariance = -1;
        var bestStart = 127;
        var bestEnd = 127;

        for (var value = 0; value < 256; value++)
        {
            weightBackground += histogram[value];
            if (weightBackground == 0)
                continue;

            var weightForeground = total - weightBackground;
            if (weightForeground == 0)
                break;

            sumBackground += (double)value * histogram[value];
            var meanBackground = sumBackground / weightBackground;
            var meanForeground = (sum - sumBackground) / weightForeground;
            var delta = meanBackground - meanForeground;
            var variance = (double)weightBackground * weightForeground * delta * delta;

            if (variance > bestVariance * (1 + 1e-9))
            {
                bestVariance = variance;
                bestStart = value;
                bestEnd = value;
            }
            else if (variance >= bestVariance * (1 - 1e-9))
            {
                // Values that separate the two clusters equally well (a plateau in the histogram,
                // typical for synthetic or heavily quantised images) all score the same here. The
                // middle of that plateau is the safest cut, because returning its lower edge can
                // fall exactly on the ink value and hide every stroke.
                bestEnd = value;
            }
        }

        return (byte)((bestStart + bestEnd) / 2);
    }
}
