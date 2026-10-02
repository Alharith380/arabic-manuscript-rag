using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Domain.Entities;

namespace ManuscriptRag.Application.Services;

public class TextChunk
{
    public string Text { get; init; } = string.Empty;
    public int StartChar { get; init; }
    public int EndChar { get; init; }
}

/// <summary>
/// A chunk produced from structural blocks. <see cref="StartChar"/>/<see cref="EndChar"/> are
/// absolute offsets in the merged document text.
///
/// For table continuations the text starts with the repeated header row, so
/// <c>Text.Length</c> may be larger than <c>EndChar - StartChar</c>; the offsets always point at the
/// rows that the chunk actually contains.
/// </summary>
public class BlockChunk
{
    public string Text { get; init; } = string.Empty;
    public int StartChar { get; init; }
    public int EndChar { get; init; }
    public int? PageNumber { get; init; }
    public BlockKind Kind { get; init; }
    public string? Section { get; init; }

    /// <summary>Ordinal of the first source block of this chunk inside the parsed block list.</summary>
    public int BlockIndex { get; init; }
}

/// <summary>
/// Splits extracted text into chunks while preserving word/sentence boundaries
/// and paragraphs as much as possible. Supports configurable size and overlap.
/// </summary>
public class ChunkingService
{
    /// <summary>
    /// Blocks of the same kind are merged only when nothing but blank lines separates them
    /// (LF and CRLF line endings included).
    /// </summary>
    private const int MaxGapBetweenBlocks = 8;

    private readonly ChunkingOptions _options;

    public ChunkingService(ChunkingOptions options)
    {
        _options = options;
        Validate();
    }

    private void Validate()
    {
        if (_options.ChunkSize <= 0)
            throw new ArgumentException("ChunkSize must be greater than zero.");
        if (_options.Overlap < 0)
            throw new ArgumentException("Overlap cannot be negative.");
        if (_options.Overlap >= _options.ChunkSize)
            throw new ArgumentException("Overlap must be smaller than ChunkSize.");
    }

    public List<TextChunk> Split(string text)
    {
        var chunks = new List<TextChunk>();

        if (string.IsNullOrWhiteSpace(text))
            return chunks;

        int start = 0;

        while (start < text.Length)
        {
            int end = FindChunkEnd(text, start);
            var chunkText = text[start..end].Trim();

            if (chunkText.Length > 0)
            {
                int effectiveStart = start + text[start..end].IndexOf(chunkText);
                chunks.Add(new TextChunk
                {
                    Text = chunkText,
                    StartChar = effectiveStart,
                    EndChar = effectiveStart + chunkText.Length
                });
            }

            if (end >= text.Length)
                break;

            start = end - _options.Overlap;
            if (start <= 0 || start >= text.Length)
                break;
        }

        return chunks;
    }

    /// <summary>
    /// Splits structural blocks into chunks.
    ///
    /// Rules that make retrieval usable on real manuscripts:
    /// * blocks of different kinds are never merged, so marginal notes, tables and notes stop
    ///   bleeding into the main text (this was the main defect of plain text chunking);
    /// * consecutive blocks of the same kind (on the same page) are merged up to <c>ChunkSize</c>;
    /// * tables are only cut at row boundaries and every continuation repeats the header row;
    /// * a heading is attached as a prefix of the block that follows it and becomes the section;
    /// * artifacts such as rules, page numbers and figure placeholders are dropped.
    /// </summary>
    public List<BlockChunk> SplitBlocks(string documentText, IReadOnlyList<DocumentBlock> blocks)
    {
        var chunks = new List<BlockChunk>();

        if (string.IsNullOrEmpty(documentText) || blocks.Count == 0)
            return chunks;

        var pendingHeadings = new List<DocumentBlock>();
        var firstPendingIndex = -1;

        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];

            if (block.Kind == BlockKind.Artifact)
                continue;

            if (block.Kind == BlockKind.Heading)
            {
                if (pendingHeadings.Count == 0)
                    firstPendingIndex = index;

                pendingHeadings.Add(block);
                continue;
            }

            var last = index;

            if (IsMergeable(block.Kind))
            {
                while (last + 1 < blocks.Count
                       && blocks[last + 1].Kind == block.Kind
                       && blocks[last + 1].PageNumber == block.PageNumber
                       && blocks[last + 1].StartChar - blocks[last].EndChar <= MaxGapBetweenBlocks)
                {
                    last++;
                }
            }

            var start = pendingHeadings.Count > 0 ? pendingHeadings[0].StartChar : block.StartChar;
            var end = blocks[last].EndChar;
            var section = pendingHeadings.Count > 0 ? JoinHeadings(pendingHeadings) : block.Section;
            var sourceIndex = pendingHeadings.Count > 0 ? firstPendingIndex : index;

            if (block.Kind == BlockKind.Table)
                chunks.AddRange(SplitTable(documentText, start, end, block.PageNumber, section, sourceIndex));
            else
                chunks.AddRange(SplitGroup(documentText, start, end, block.Kind, block.PageNumber, section, sourceIndex));

            pendingHeadings.Clear();
            firstPendingIndex = -1;
            index = last;
        }

        // Headings that were not followed by any content still carry their title.
        if (pendingHeadings.Count > 0)
        {
            chunks.AddRange(SplitGroup(
                documentText,
                pendingHeadings[0].StartChar,
                pendingHeadings[^1].EndChar,
                BlockKind.Heading,
                pendingHeadings[0].PageNumber,
                JoinHeadings(pendingHeadings),
                firstPendingIndex));
        }

        return chunks;
    }

    /// <summary>Plain splitting of one block kind: exact offsets, overlap inside the same kind only.</summary>
    private IEnumerable<BlockChunk> SplitGroup(
        string documentText,
        int start,
        int end,
        BlockKind kind,
        int? pageNumber,
        string? section,
        int blockIndex)
    {
        var slice = documentText[start..end];

        foreach (var chunk in Split(slice))
        {
            yield return new BlockChunk
            {
                Text = chunk.Text,
                StartChar = start + chunk.StartChar,
                EndChar = start + chunk.EndChar,
                PageNumber = pageNumber,
                Kind = kind,
                Section = section,
                BlockIndex = blockIndex
            };
        }
    }

    /// <summary>
    /// Splits a table only at row boundaries and repeats the header row in every continuation, so
    /// a chunk taken from the middle of a long table still says what its columns mean.
    /// </summary>
    private List<BlockChunk> SplitTable(
        string documentText,
        int start,
        int end,
        int? pageNumber,
        string? section,
        int blockIndex)
    {
        var chunks = new List<BlockChunk>();
        var slice = documentText[start..end];
        var lines = TextLines.Split(slice);

        if (lines.Count == 0)
            return chunks;

        var firstRow = -1;
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Text.TrimStart().StartsWith('|'))
            {
                firstRow = index;
                break;
            }
        }

        if (firstRow < 0)
        {
            // No table row at all: treat it as plain text rather than losing the content.
            chunks.AddRange(SplitGroup(documentText, start, end, BlockKind.Table, pageNumber, section, blockIndex));
            return chunks;
        }

        if (slice.Length <= _options.ChunkSize)
        {
            chunks.Add(new BlockChunk
            {
                Text = slice.Trim(),
                StartChar = start,
                EndChar = end,
                PageNumber = pageNumber,
                Kind = BlockKind.Table,
                Section = section,
                BlockIndex = blockIndex
            });

            return chunks;
        }

        var headerRows = 0;
        if (IsSeparatorRow(lines[firstRow].Text))
            headerRows = 1;
        else if (firstRow + 1 < lines.Count && IsSeparatorRow(lines[firstRow + 1].Text))
            headerRows = 2;

        var header = headerRows > 0
            ? slice[lines[firstRow].Start..lines[firstRow + headerRows - 1].End].Trim()
            : null;

        var partStart = -1;
        var partEnd = -1;
        var length = header?.Length ?? 0;

        for (var index = firstRow + headerRows; index < lines.Count; index++)
        {
            var line = lines[index];

            if (line.Text.Trim().Length == 0)
                continue;

            var lineLength = line.Length + 1;

            if (partStart >= 0 && length + lineLength > _options.ChunkSize)
            {
                chunks.Add(CreateTableChunk(slice, header, start, partStart, partEnd, pageNumber, section, blockIndex));
                partStart = -1;
                length = header?.Length ?? 0;
            }

            if (partStart < 0)
                partStart = line.Start;

            partEnd = line.End;
            length += lineLength;
        }

        if (partStart >= 0)
            chunks.Add(CreateTableChunk(slice, header, start, partStart, partEnd, pageNumber, section, blockIndex));

        return chunks;
    }

    private static BlockChunk CreateTableChunk(
        string slice,
        string? header,
        int absoluteStart,
        int rowStart,
        int rowEnd,
        int? pageNumber,
        string? section,
        int blockIndex)
    {
        var body = slice[rowStart..rowEnd].Trim();
        var text = string.IsNullOrEmpty(header) ? body : $"{header}\n{body}";

        return new BlockChunk
        {
            Text = text,
            StartChar = absoluteStart + rowStart,
            EndChar = absoluteStart + rowEnd,
            PageNumber = pageNumber,
            Kind = BlockKind.Table,
            Section = section,
            BlockIndex = blockIndex
        };
    }

    /// <summary>Markdown table separator row: <c>| --- | :--: |</c>.</summary>
    private static bool IsSeparatorRow(string line)
    {
        var trimmed = line.Trim();

        if (trimmed.Length < 3 || !trimmed.StartsWith('|') || !trimmed.Contains('-'))
            return false;

        foreach (var character in trimmed)
        {
            if (character is not ('|' or '-' or ':' or ' '))
                return false;
        }

        return true;
    }

    /// <summary>Kinds whose consecutive occurrences may travel in the same chunk.</summary>
    private static bool IsMergeable(BlockKind kind) =>
        kind is BlockKind.Paragraph or BlockKind.List or BlockKind.Quote or BlockKind.Footnote;

    private static string? JoinHeadings(List<DocumentBlock> headings)
    {
        var titles = headings
            .Select(heading => heading.Text.TrimStart('#').Trim())
            .Where(title => title.Length > 0)
            .ToList();

        return titles.Count == 0 ? null : string.Join(" > ", titles);
    }

    private int FindChunkEnd(string text, int start)
    {
        int target = start + _options.ChunkSize;
        if (target >= text.Length)
            return text.Length;

        var paragraphWindowEnd = Math.Min(target + _options.Overlap, text.Length);

        // Prefer paragraph boundary.
        int paragraphBreak = FindLastDelimiter(text, start, paragraphWindowEnd, new[] { "\n\n", "\r\n\r\n" });
        if (paragraphBreak > start)
            return paragraphBreak;

        // Prefer sentence boundary (Arabic and Western punctuation).
        int sentenceEnd = FindLastDelimiter(text, start, paragraphWindowEnd, new[] { ".", "؟", "!", "،", ";" });
        if (sentenceEnd > start)
            return sentenceEnd;

        // Fall back to word boundary.
        int wordEnd = FindLastWordBoundary(text, start, target);
        if (wordEnd > start)
            return wordEnd;

        return target;
    }

    private static int FindLastDelimiter(string text, int start, int end, string[] delimiters)
    {
        int best = -1;
        foreach (var delim in delimiters)
        {
            int pos = start + delim.Length;
            while (pos <= end - delim.Length)
            {
                int idx = text.IndexOf(delim, pos, StringComparison.Ordinal);
                if (idx < 0 || idx > end - delim.Length)
                    break;
                best = Math.Max(best, idx + delim.Length);
                pos = idx + delim.Length;
            }
        }
        return best;
    }

    private static int FindLastWordBoundary(string text, int start, int end)
    {
        for (int i = end; i > start; i--)
        {
            if (char.IsWhiteSpace(text[i - 1]))
                return i;
        }
        return -1;
    }
}
