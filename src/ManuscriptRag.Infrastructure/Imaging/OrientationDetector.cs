namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Decides whether a sheet is upright, sideways (90/270 degrees) or upside down (180 degrees).
///
/// Two script agnostic signals are combined:
/// 1. transposition: when the text lines are horizontal, the row ink profile alternates between
///    inked and blank rows, which gives a much higher row variance than when the lines are
///    vertical.
/// 2. flip: inside a text line most of the ink sits below the vertical middle of the line box
///    (thick body and baseline strokes at the bottom, thin ascenders and diacritics above). If the
///    ink mass clearly sits above the middle, the sheet is upside down.
///
/// Both signals are deliberately conservative: they are only used when they are unambiguous,
/// otherwise the sheet is left as it is instead of risking an upside down page.
/// </summary>
internal static class OrientationDetector
{
    /// <summary>Rotation to apply (degrees clockwise) together with the evidence behind the decision.</summary>
    internal readonly record struct Orientation(int Degrees, double TransposeRatio, double FlipEvidence);

    public static Orientation Detect(GrayImage analysis, double transposeRatio, double flipMargin)
    {
        if (analysis.Width < 32 || analysis.Height < 32)
            return new Orientation(0, 1, 0);

        var threshold = OtsuThreshold.Compute(analysis.Pixels);
        var uprightVariance = ProjectionProfile.Variance(
            ProjectionProfile.RowInkCounts(analysis, threshold));

        var transposed = analysis.Rotate90Clockwise();
        var transposedVariance = ProjectionProfile.Variance(
            ProjectionProfile.RowInkCounts(transposed, threshold));

        var ratio = uprightVariance <= 0
            ? (transposedVariance > 0 ? double.PositiveInfinity : 1)
            : transposedVariance / uprightVariance;

        var transposedWins = transposedVariance > uprightVariance * Math.Max(1.01, transposeRatio);
        var candidate = transposedWins ? transposed : analysis;
        var flipEvidence = FlipEvidence(candidate, threshold);

        var degrees = transposedWins ? 90 : 0;

        if (flipEvidence < -Math.Abs(flipMargin))
            degrees += 180;

        return new Orientation(degrees % 360, ratio, flipEvidence);
    }

    /// <summary>
    /// Signed asymmetry of the ink mass inside the detected text lines. Positive means the ink
    /// sits below the middle of the line boxes (upright), clearly negative means it sits above
    /// (upside down), 0 means no reliable line structure was found.
    /// </summary>
    public static double FlipEvidence(GrayImage image, byte threshold)
    {
        var rows = ProjectionProfile.RowInkCounts(image, threshold);
        var smoothed = Smooth(rows);

        var peak = 0.0;
        foreach (var value in smoothed)
        {
            if (value > peak)
                peak = value;
        }

        if (peak < 4)
            return 0;

        var cut = Math.Max(1.0, peak * 0.15);
        double weighted = 0, totalMass = 0;

        foreach (var (start, end) in FindBands(smoothed, cut))
        {
            var span = end - start;

            if (span < 4)
                continue;

            double mass = 0, moment = 0;

            for (var row = start; row <= end; row++)
            {
                mass += rows[row];
                moment += (double)rows[row] * (row - start);
            }

            if (mass <= 0)
                continue;

            var relative = moment / mass / span;

            weighted += (relative - 0.5) * mass;
            totalMass += mass;
        }

        return totalMass <= 0 ? 0 : weighted / totalMass;
    }

    private static double[] Smooth(int[] values)
    {
        var result = new double[values.Length];

        for (var i = 0; i < values.Length; i++)
        {
            var previous = values[Math.Max(0, i - 1)];
            var next = values[Math.Min(values.Length - 1, i + 1)];
            result[i] = ((previous + (2.0 * values[i]) + next) / 4.0);
        }

        return result;
    }

    /// <summary>
    /// Groups rows above the cut into text line bands, merging gaps of at most two rows so that
    /// descenders and diacritics stay inside their line.
    /// </summary>
    private static List<(int Start, int End)> FindBands(double[] profile, double cut)
    {
        var bands = new List<(int Start, int End)>();
        var start = -1;
        var lastAbove = -1;

        for (var row = 0; row < profile.Length; row++)
        {
            if (profile[row] >= cut)
            {
                if (start < 0)
                    start = row;

                lastAbove = row;
            }
            else if (start >= 0 && row - lastAbove > 2)
            {
                bands.Add((start, lastAbove));
                start = -1;
            }
        }

        if (start >= 0)
            bands.Add((start, lastAbove));

        return bands;
    }
}
