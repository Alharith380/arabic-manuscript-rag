namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Estimates how far the text baselines are tilted (sheared projection profile method).
///
/// For every candidate angle the ink pixels are projected onto rows after a shear of
/// <c>row + tan(angle) * (x - centreX)</c>. When the angle cancels the tilt of the baselines,
/// each text line collapses onto a single row and the row profile shows sharp peaks, which is
/// exactly what <see cref="ProjectionProfile.AdjacentDifferenceEnergy"/> measures. A coarse scan
/// followed by a fine scan around the winner gives a resolution well below half a degree.
///
/// The search is meant to run on a downscaled analysis copy: angles are scale invariant, so the
/// measured tilt applies to the full resolution image as well.
/// </summary>
internal static class SkewEstimator
{
    /// <summary>
    /// Returns the tilt of the baselines in degrees: positive means the lines fall towards the
    /// right edge of the image, so the correction is a clockwise rotation of the same magnitude
    /// in the opposite direction (<see cref="PixelRotator.RotateClockwise"/> with a negative angle).
    /// </summary>
    /// <param name="confidence">
    /// Ratio between the winning score and the score at zero degrees: 1 means no improvement over
    /// the uncorrected sheet, values clearly above 1 mean the tilt is really there.
    /// </param>
    public static double Estimate(
        GrayImage image,
        double maxDegrees,
        out double confidence,
        double coarseStepDegrees = 0.5,
        double fineStepDegrees = 0.1)
    {
        confidence = 1;

        if (maxDegrees <= 0 || image.Width < 16 || image.Height < 16)
            return 0;

        var threshold = OtsuThreshold.Compute(image.Pixels);
        var ink = CollectInkPixels(image, threshold);

        // Fewer than a handful of ink pixels per row means there is nothing to align.
        if (ink.Length < image.Width || ink.Length < 64)
            return 0;

        var centerX = (image.Width - 1) / 2.0;
        var maxShift = (int)Math.Ceiling(Math.Tan(maxDegrees * Math.PI / 180.0) * (image.Width / 2.0 + 1)) + 1;
        var offset = maxShift + 1;
        var profile = new int[image.Height + (2 * maxShift) + 2];

        var scoreAtZero = Math.Max(1, Score(ink, centerX, 0, profile, offset));
        double bestCoarse = 0, bestCoarseScore = double.NegativeInfinity;

        for (var angle = -maxDegrees; angle <= maxDegrees + 1e-9; angle += coarseStepDegrees)
        {
            var score = Score(ink, centerX, angle, profile, offset);
            if (score > bestCoarseScore)
            {
                bestCoarseScore = score;
                bestCoarse = angle;
            }
        }

        var best = bestCoarse;
        var bestScore = bestCoarseScore;

        for (var angle = bestCoarse - coarseStepDegrees; angle <= bestCoarse + coarseStepDegrees + 1e-9; angle += fineStepDegrees)
        {
            var score = Score(ink, centerX, angle, profile, offset);
            if (score > bestScore)
            {
                bestScore = score;
                best = angle;
            }
        }

        confidence = bestScore / scoreAtZero;

        // 'best' is the shear that flattens the baselines, the tilt itself is its negation.
        return -Math.Round(best, 3);
    }

    private static double Score(
        (int X, int Y)[] ink,
        double centerX,
        double degrees,
        int[] profile,
        int offset)
    {
        Array.Clear(profile);
        var slope = Math.Tan(degrees * Math.PI / 180.0);

        foreach (var (x, y) in ink)
        {
            var row = offset + y + (int)Math.Round(slope * (x - centerX));

            if ((uint)row < (uint)profile.Length)
                profile[row]++;
        }

        return ProjectionProfile.AdjacentDifferenceEnergy(profile);
    }

    private static (int X, int Y)[] CollectInkPixels(GrayImage image, byte threshold)
    {
        var pixels = image.Pixels;
        var width = image.Width;
        var ink = new List<(int X, int Y)>(width * image.Height / 8);

        for (var y = 0; y < image.Height; y++)
        {
            var rowOffset = y * width;

            for (var x = 0; x < width; x++)
            {
                if (pixels[rowOffset + x] < threshold)
                    ink.Add((x, y));
            }
        }

        return ink.ToArray();
    }
}
