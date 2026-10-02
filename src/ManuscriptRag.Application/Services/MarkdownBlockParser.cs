using ManuscriptRag.Domain.Entities;

namespace ManuscriptRag.Application.Services;

/// <summary>
/// Turns the markdown produced by the OCR provider into structural blocks (paragraphs, tables,
/// headings, marginal notes, footnotes, page artifacts).
///
/// The parser is line based and syntax driven on purpose: it never rewrites or normalises the
/// text, so it keeps three guarantees the rest of the pipeline relies on:
/// * every block is exactly <c>markdown[StartChar..EndChar]</c> (offsets are always exact);
/// * blocks are contiguous, ordered and never overlap;
/// * blocks carry their page number and inherit the nearest preceding heading as their section.
/// </summary>
public class MarkdownBlockParser
{
    /// <summary>
    /// Parses one page of OCR markdown.
    /// </summary>
    /// <param name="markdown">Page markdown as returned by the provider.</param>
    /// <param name="pageNumber">Logical page number (1-based) to stamp on every block.</param>
    /// <param name="baseOffset">Offset of this page inside the merged document text.</param>
    public List<DocumentBlock> Parse(string markdown, int? pageNumber = null, int baseOffset = 0)
    {
        var blocks = new List<DocumentBlock>();

        if (string.IsNullOrWhiteSpace(markdown))
            return blocks;

        var lines = TextLines.Split(markdown);
        string? section = null;
        var index = 0;

        while (index < lines.Count)
        {
            var startIndex = index;
            var trimmed = lines[index].Text.TrimStart();

            if (trimmed.Length == 0)
            {
                index++;
                continue;
            }

            BlockKind kind;
            var level = 0;
            var isHeading = false;

            if (IsFence(trimmed))
            {
                kind = BlockKind.Other;
                index = ConsumeFence(lines, index);
            }
            else if (IsArtifactLine(trimmed))
            {
                kind = BlockKind.Artifact;
            }
            else if (TryReadHeading(trimmed, out level))
            {
                kind = BlockKind.Heading;
                isHeading = true;
            }
            else if (IsTableRow(trimmed))
            {
                kind = BlockKind.Table;
                index = ConsumeRun(lines, index, static line => IsTableRow(line.Text.TrimStart()));
            }
            else if (trimmed.StartsWith('>'))
            {
                kind = BlockKind.Quote;
                index = ConsumeRun(lines, index, static line => line.Text.TrimStart().StartsWith('>'));
            }
            else if (IsFootnoteLine(trimmed))
            {
                kind = BlockKind.Footnote;
                index = ConsumeRun(lines, index, static line => IsFootnoteLine(line.Text.TrimStart()));
            }
            else if (IsListMarker(trimmed))
            {
                kind = BlockKind.List;
                index = ConsumeRun(lines, index, static line => IsListLine(line.Text));
            }
            else
            {
                kind = BlockKind.Paragraph;
                index = ConsumeRun(lines, index, static line => IsParagraphLine(line.Text.TrimStart()));
            }

            var last = lines[index];
            var headingText = isHeading ? trimmed.TrimStart('#').Trim() : null;

            if (headingText is { Length: > 0 })
                section = headingText;

            blocks.Add(new DocumentBlock
            {
                Kind = kind,
                Text = markdown[lines[startIndex].Start..last.End],
                StartChar = baseOffset + lines[startIndex].Start,
                EndChar = baseOffset + last.End,
                PageNumber = pageNumber,
                Level = level,
                Section = kind == BlockKind.Heading ? headingText : section
            });

            index++;
        }

        return blocks;
    }

    /// <summary>Last line index of the run that starts at <paramref name="start"/> and keeps matching.</summary>
    private static int ConsumeRun(List<TextLine> lines, int start, Func<TextLine, bool> continues)
    {
        var index = start;

        while (index + 1 < lines.Count && continues(lines[index + 1]))
            index++;

        return index;
    }

    /// <summary>Last line index of a fenced block (consumes the rest when the fence is never closed).</summary>
    private static int ConsumeFence(List<TextLine> lines, int start)
    {
        for (var index = start + 1; index < lines.Count; index++)
        {
            if (IsFence(lines[index].Text.TrimStart()))
                return index;
        }

        return lines.Count - 1;
    }

    private static bool IsFence(string trimmed) => trimmed.StartsWith("```", StringComparison.Ordinal);

    /// <summary>Rules, figure placeholders and lone page numbers carry no text worth indexing.</summary>
    private static bool IsArtifactLine(string trimmed) =>
        IsHorizontalRule(trimmed) || IsImageOnly(trimmed) || IsLoneNumber(trimmed);

    private static bool IsHorizontalRule(string trimmed)
    {
        var marker = '\0';
        var count = 0;

        foreach (var character in trimmed)
        {
            if (character == ' ')
                continue;

            if (marker == '\0')
            {
                if (character is not ('-' or '*' or '_'))
                    return false;

                marker = character;
            }
            else if (character != marker)
            {
                return false;
            }

            count++;
        }

        return marker != '\0' && count >= 3;
    }

    private static bool IsImageOnly(string trimmed) =>
        trimmed.StartsWith("![", StringComparison.Ordinal) && trimmed.EndsWith(')') && trimmed.Contains("](");

    private static bool IsLoneNumber(string trimmed)
    {
        if (trimmed.Length is 0 or > 4)
            return false;

        foreach (var character in trimmed)
        {
            if (!char.IsDigit(character))
                return false;
        }

        return true;
    }

    private static bool TryReadHeading(string trimmed, out int level)
    {
        level = 0;
        var hashes = 0;

        while (hashes < trimmed.Length && trimmed[hashes] == '#')
            hashes++;

        if (hashes is 0 or > 6)
            return false;

        if (hashes < trimmed.Length && trimmed[hashes] != ' ')
            return false;

        level = hashes;
        return true;
    }

    private static bool IsTableRow(string trimmed) =>
        trimmed.Length > 1 && trimmed.StartsWith('|');

    /// <summary>Footnote or gloss line: <c>[^1]</c>, <c>[1]:</c>, <c>(1)</c> or <c>(*)</c> at line start.</summary>
    private static bool IsFootnoteLine(string trimmed)
    {
        if (trimmed.StartsWith("[^", StringComparison.Ordinal))
            return true;

        if (trimmed.Length > 3 && trimmed[0] == '(' && (char.IsDigit(trimmed[1]) || trimmed[1] == '*')
            && trimmed[2] == ')')
        {
            return true;
        }

        if (trimmed.Length < 3 || trimmed[0] != '[')
            return false;

        var digits = 1;
        while (digits < trimmed.Length && char.IsDigit(trimmed[digits]))
            digits++;

        if (digits == 1 || digits >= trimmed.Length || trimmed[digits] != ']')
            return false;

        return digits + 1 >= trimmed.Length || trimmed[digits + 1] is ':' or '.' or ' ' or '-';
    }

    private static bool IsListMarker(string trimmed)
    {
        if (trimmed.Length < 2)
            return false;

        if (trimmed[0] is '-' or '*' or '+' && trimmed[1] == ' ')
            return true;

        var digits = 0;
        while (digits < trimmed.Length && char.IsDigit(trimmed[digits]))
            digits++;

        return digits > 0 && digits + 1 < trimmed.Length
            && trimmed[digits] is '.' or ')' && trimmed[digits + 1] == ' ';
    }

    private static bool IsListLine(string text)
    {
        var trimmed = text.TrimStart();
        return IsListMarker(trimmed) || (text.Length > text.TrimStart().Length && trimmed.Length > 0);
    }

    /// <summary>Text that belongs to a paragraph: not empty and not the start of another kind.</summary>
    private static bool IsParagraphLine(string trimmed) =>
        trimmed.Length > 0
        && !IsFence(trimmed)
        && !IsArtifactLine(trimmed)
        && !IsTableRow(trimmed)
        && !trimmed.StartsWith('>')
        && !IsFootnoteLine(trimmed)
        && !IsListMarker(trimmed)
        && !TryReadHeading(trimmed, out _);
}
