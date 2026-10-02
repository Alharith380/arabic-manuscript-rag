namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>Result of spread detection: where to cut the sheet into a left and a right page.</summary>
/// <param name="LeftEnd">Exclusive end of the left page (left page = 0 .. LeftEnd - 1).</param>
/// <param name="RightStart">Inclusive start of the right page (right page = RightStart .. width - 1).</param>
/// <param name="Kind">Which signal produced the split (spine shadow or light gutter).</param>
/// <param name="Confidence">Strength of the signal, roughly 0..1.</param>
internal sealed record GutterSplit(int LeftEnd, int RightStart, string Kind, double Confidence);

/// <summary>
/// Detects the fold of an open book photographed as one sheet.
///
/// Two independent signatures are looked for in a narrow band around the horizontal centre:
/// * a spine shadow: a thin run of columns that are dark over almost the full height of the sheet;
/// * a light gutter: a thin run of columns that is clearly brighter than the surrounding text area.
///
/// A split is only reported when both halves carry a substantial share of the ink and when each
/// half looks like a page, so wide single pages without a fold are left alone.
/// </summary>
internal static class SpreadSplitter
{
    public static GutterSplit? FindGutter(
        GrayImage analysis,
        double minAspectRatio,
        double searchBandPercent,
        double minPageInkShare)
    {
        var width = analysis.Width;
        var height = analysis.Height;

        if (width < 60 || height < 40)
            return null;

        if ((double)width / height < minAspectRatio)
            return null;

        var threshold = OtsuThreshold.Compute(analysis.Pixels);
        var counts = ProjectionProfile.ColumnInkCounts(analysis, threshold);
        long totalInk = 0;

        foreach (var count in counts)
        {
            totalInk += count;
        }

        if (totalInk < 100)
            return null;

        var coverage = new double[width];
        for (var x = 0; x < width; x++)
        {
            coverage[x] = (double)counts[x] / height;
        }

        var halfBand = Math.Max(4, (int)Math.Round(width * searchBandPercent / 100.0));
        var center = width / 2;
        var bandStart = Math.Max(1, center - halfBand);
        var bandEnd = Math.Min(width - 2, center + halfBand);

        if (bandEnd <= bandStart)
            return null;

        var smoothed = ProjectionProfile.MovingAverage(coverage, Math.Max(1, (int)Math.Round(width * 0.01)));
        var candidate = FindSpineShadow(coverage, bandStart, bandEnd, width)
            ?? FindLightGutter(smoothed, bandStart, bandEnd, width);

        if (candidate is null)
            return null;

        if (candidate.LeftEnd < width * 0.25 || candidate.RightStart > width * 0.75)
            return null;

        long leftInk = 0, rightInk = 0;

        for (var x = 0; x < candidate.LeftEnd; x++)
        {
            leftInk += counts[x];
        }

        for (var x = candidate.RightStart; x < width; x++)
        {
            rightInk += counts[x];
        }

        if (leftInk < totalInk * minPageInkShare || rightInk < totalInk * minPageInkShare)
            return null;

        return candidate;
    }

    /// <summary>Thin, nearly full height dark run: the shadow inside the fold of a bound book.</summary>
    private static GutterSplit? FindSpineShadow(double[] coverage, int bandStart, int bandEnd, int width)
    {
        var peakIndex = bandStart;
        var peak = 0.0;

        for (var x = bandStart; x <= bandEnd; x++)
        {
            if (coverage[x] > peak)
            {
                peak = coverage[x];
                peakIndex = x;
            }
        }

        if (peak < 0.6)
            return null;

        var (start, end) = RunAround(coverage, peakIndex, value => value >= peak * 0.5);

        if (end - start + 1 > width * 0.08)
            return null;

        return new GutterSplit(start, end + 1, "spine shadow", peak);
    }

    /// <summary>Thin, clearly brighter run: the two pages meet without a readable shadow.</summary>
    private static GutterSplit? FindLightGutter(double[] smoothed, int bandStart, int bandEnd, int width)
    {
        var minimumIndex = bandStart;
        var minimum = double.MaxValue;

        for (var x = bandStart; x <= bandEnd; x++)
        {
            if (smoothed[x] < minimum)
            {
                minimum = smoothed[x];
                minimumIndex = x;
            }
        }

        var band = new double[bandEnd - bandStart + 1];
        Array.Copy(smoothed, bandStart, band, 0, band.Length);
        var median = Median(band);

        if (median <= 0.02 || minimum > median * 0.4)
            return null;

        var limit = Math.Max(minimum * 1.5, median * 0.6);
        var (start, end) = RunAround(smoothed, minimumIndex, value => value <= limit);

        if (end - start + 1 > width * 0.06)
            return null;

        var confidence = Math.Clamp(1 - (minimum / median), 0, 1);
        return new GutterSplit(start, end + 1, "light gutter", confidence);
    }

    private static (int Start, int End) RunAround(double[] values, int index, Func<double, bool> predicate)
    {
        var start = index;
        while (start - 1 >= 0 && predicate(values[start - 1]))
            start--;

        var end = index;
        while (end + 1 < values.Length && predicate(values[end + 1]))
            end++;

        return (start, end);
    }

    private static double Median(double[] values)
    {
        var copy = (double[])values.Clone();
        Array.Sort(copy);
        return copy[copy.Length / 2];
    }
}
