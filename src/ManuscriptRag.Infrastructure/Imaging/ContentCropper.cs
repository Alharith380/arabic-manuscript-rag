namespace ManuscriptRag.Infrastructure.Imaging;

/// <summary>
/// Finds the part of the sheet that actually carries content.
///
/// Scanners add black borders, cameras add desk, table and shadow, and old printed pages carry a
/// frame rule around the text. All of that lands in the OCR request as noise (or worse, as a
/// table/figure), so it is trimmed here. Marginalia that live inside the page are kept, because
/// they are part of the content the pipeline has to preserve.
/// </summary>
internal static class ContentCropper
{
    /// <summary>
    /// Content box of the sheet, or null when the sheet is blank, when the box looks implausible
    /// or when cropping would not remove anything meaningful.
    /// </summary>
    /// <param name="paddingPercent">Margin kept around the detected content, in percent of its size.</param>
    /// <param name="minInkRatio">Minimum ink share of a row/column to count as content.</param>
    /// <param name="maxFrameBands">How many nested frame rules may be trimmed per side.</param>
    public static CropRect? FindContentBox(
        GrayImage image,
        double paddingPercent,
        double minInkRatio,
        int maxFrameBands = 4)
    {
        var threshold = OtsuThreshold.Compute(image.Pixels);
        var rowCounts = ProjectionProfile.RowInkCounts(image, threshold);
        var columnCounts = ProjectionProfile.ColumnInkCounts(image, threshold);

        // 1. Solid scanner background / black scan border: rows and columns that are dark over most
        //    of their length cannot be text (text rows peak around half their length, a scanner
        //    border is uniformly black), so they are dropped first. A plain ink bounding box would
        //    keep such a border, because the border is made of ink as well.
        var top = 0;
        var bottom = image.Height - 1;
        var solidRow = image.Width * 0.75;

        while (top < bottom && rowCounts[top] >= solidRow && (bottom - top + 1) > image.Height * 0.4)
            top++;

        while (bottom > top && rowCounts[bottom] >= solidRow && (bottom - top + 1) > image.Height * 0.4)
            bottom--;

        var left = 0;
        var right = image.Width - 1;
        var solidColumn = (bottom - top + 1) * 0.75;

        while (left < right && columnCounts[left] >= solidColumn && (right - left + 1) > image.Width * 0.4)
            left++;

        while (right > left && columnCounts[right] >= solidColumn && (right - left + 1) > image.Width * 0.4)
            right--;

        // 2. Ink bounding box, measured on the trimmed view so that the border rows and columns
        //    that were just dropped cannot leak back in through the projections.
        var view = image.Crop(new CropRect(left, top, right - left + 1, bottom - top + 1));

        if (view.Width < 8 || view.Height < 8)
            return null;

        var viewRowCounts = ProjectionProfile.RowInkCounts(view, threshold);
        var viewColumnCounts = ProjectionProfile.ColumnInkCounts(view, threshold);
        var rowMinimum = Math.Max(1, (int)Math.Round(view.Width * minInkRatio));
        var columnMinimum = Math.Max(1, (int)Math.Round(view.Height * minInkRatio));

        var viewTop = FirstAtLeast(viewRowCounts, rowMinimum, 0, view.Height - 1);
        var viewBottom = LastAtLeast(viewRowCounts, rowMinimum, 0, view.Height - 1);
        var viewLeft = FirstAtLeast(viewColumnCounts, columnMinimum, 0, view.Width - 1);
        var viewRight = LastAtLeast(viewColumnCounts, columnMinimum, 0, view.Width - 1);

        if (viewTop < 0 || viewLeft < 0 || viewBottom < viewTop || viewRight < viewLeft)
            return null;

        // 3. Frame rules: thin lines that cover the full width or height of the content are print
        //    decorations, not text, so they are trimmed away (up to maxFrameBands per side).
        for (var band = 0; band < maxFrameBands; band++)
        {
            var width = viewRight - viewLeft + 1;
            var height = viewBottom - viewTop + 1;
            var rowDepth = Math.Max(2, (int)(height * 0.03));
            var columnDepth = Math.Max(2, (int)(width * 0.03));
            var changed = false;

            var topTrim = LeadingRuleDepth(viewRowCounts, viewTop, 1, rowDepth, width);
            if (topTrim > 0)
            {
                viewTop += topTrim;
                changed = true;
            }

            var bottomTrim = LeadingRuleDepth(viewRowCounts, viewBottom, -1, rowDepth, width);
            if (bottomTrim > 0)
            {
                viewBottom -= bottomTrim;
                changed = true;
            }

            var leftTrim = LeadingRuleDepth(viewColumnCounts, viewLeft, 1, columnDepth, height);
            if (leftTrim > 0)
            {
                viewLeft += leftTrim;
                changed = true;
            }

            var rightTrim = LeadingRuleDepth(viewColumnCounts, viewRight, -1, columnDepth, height);
            if (rightTrim > 0)
            {
                viewRight -= rightTrim;
                changed = true;
            }

            if (!changed)
                break;

            // Never let the frame stripping eat the page.
            if (viewBottom - viewTop + 1 < height * 0.3 || viewRight - viewLeft + 1 < width * 0.3)
                return null;
        }

        if (viewBottom <= viewTop || viewRight <= viewLeft)
            return null;

        if ((viewRight - viewLeft + 1) < view.Width * 0.1 || (viewBottom - viewTop + 1) < view.Height * 0.1)
            return null;

        // 4. Back to image coordinates, with the padding that keeps the surroundings of the content.
        var padX = (int)Math.Round((viewRight - viewLeft + 1) * paddingPercent / 100.0);
        var padY = (int)Math.Round((viewBottom - viewTop + 1) * paddingPercent / 100.0);

        var x0 = Math.Clamp(left + viewLeft - padX, 0, image.Width - 1);
        var y0 = Math.Clamp(top + viewTop - padY, 0, image.Height - 1);
        var x1 = Math.Clamp(left + viewRight + padX, x0, image.Width - 1);
        var y1 = Math.Clamp(top + viewBottom + padY, y0, image.Height - 1);

        var rect = new CropRect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);

        // Nothing worth cropping.
        return rect.AreaRatioOf(image) > 0.995 ? null : rect;
    }

    /// <summary>
    /// Counts the rows (or columns) that belong to a frame rule hugging the given edge: a rule is
    /// a line covering at least half of the content on the other axis, and it is only accepted if
    /// its first row/column starts within 35% of the allowed depth. Returns 0 when no rule is found.
    /// </summary>
    private static int LeadingRuleDepth(int[] counts, int startIndex, int step, int maxDepth, int spanLength)
    {
        var coverage = spanLength * 0.5;
        var nearDepth = Math.Max(1, (int)Math.Round(maxDepth * 0.35));
        var first = -1;

        for (var offset = 0; offset <= nearDepth; offset++)
        {
            var index = startIndex + (step * offset);

            if (index < 0 || index >= counts.Length)
                return 0;

            if (counts[index] >= coverage)
            {
                first = index;
                break;
            }
        }

        if (first < 0)
            return 0;

        var last = first;
        var gap = 0;

        for (var offset = 1; offset <= maxDepth; offset++)
        {
            var index = first + (step * offset);

            if (index < 0 || index >= counts.Length)
                break;

            if (counts[index] >= coverage)
            {
                last = index;
                gap = 0;
            }
            else if (++gap > 1)
            {
                break;
            }
        }

        return Math.Abs(last - first) + 1;
    }

    private static int FirstAtLeast(int[] counts, int minimum, int from, int to)
    {
        for (var i = Math.Max(0, from); i <= Math.Min(to, counts.Length - 1); i++)
        {
            if (counts[i] >= minimum)
                return i;
        }

        return -1;
    }

    private static int LastAtLeast(int[] counts, int minimum, int from, int to)
    {
        for (var i = Math.Min(to, counts.Length - 1); i >= Math.Max(0, from); i--)
        {
            if (counts[i] >= minimum)
                return i;
        }

        return -1;
    }
}
