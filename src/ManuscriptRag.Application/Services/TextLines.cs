namespace ManuscriptRag.Application.Services;

/// <summary>One line of text together with its offsets in the source string.</summary>
internal readonly record struct TextLine(int Start, int End, string Text)
{
    public int Length => End - Start;
}

/// <summary>Line splitting that keeps offsets, shared by the markdown parser and the chunker.</summary>
internal static class TextLines
{
    /// <summary>
    /// Splits text into lines, keeping the offsets of every line (line breaks excluded, so a line
    /// is always exactly <c>text[Start..End]</c>). Handles LF, CRLF and repeated carriage returns
    /// (a document saved on Windows and re-serialised can carry <c>CR CR LF</c> breaks).
    /// </summary>
    public static List<TextLine> Split(string text)
    {
        var lines = new List<TextLine>();

        if (string.IsNullOrEmpty(text))
            return lines;

        var start = 0;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\n')
                continue;

            var end = TrimCarriageReturns(text, start, i);
            lines.Add(new TextLine(start, end, text[start..end]));
            start = i + 1;
        }

        if (start < text.Length)
        {
            var end = TrimCarriageReturns(text, start, text.Length);
            lines.Add(new TextLine(start, end, text[start..end]));
        }

        return lines;
    }

    /// <summary>
    /// End of the line content: the carriage returns that belong to a line break never become part
    /// of the line text, so both CRLF and CR CR LF stay invisible to the parser.
    /// </summary>
    private static int TrimCarriageReturns(string text, int start, int end)
    {
        while (end > start && text[end - 1] == '\r')
            end--;

        return end;
    }
}
