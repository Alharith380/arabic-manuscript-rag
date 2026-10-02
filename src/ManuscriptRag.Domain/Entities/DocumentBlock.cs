namespace ManuscriptRag.Domain.Entities;

/// <summary>
/// Structural kind of a text block extracted from a page.
///
/// The OCR provider returns markdown (plus page numbers), not layout rectangles, so the markdown
/// syntax — tables, headings, list markers, quotes, footnote markers — is the structure available
/// to the pipeline. Blocks therefore carry character ranges, not bounding boxes.
/// </summary>
public enum BlockKind
{
    Paragraph = 0,
    Heading = 1,
    Table = 2,
    List = 3,

    /// <summary>Blockquote. In OCR output this is usually a marginal note.</summary>
    Quote = 4,

    /// <summary>Footnote, gloss or interlinear note referenced by a marker.</summary>
    Footnote = 5,

    /// <summary>Horizontal rule, figure placeholder, lone page number: carries no text to index.</summary>
    Artifact = 6,

    /// <summary>Fenced block (formula, figure caption, ...).</summary>
    Other = 7
}

/// <summary>
/// One structural unit of a page: a paragraph, a table, a heading, a marginal note, a footnote.
///
/// <see cref="StartChar"/> and <see cref="EndChar"/> are absolute offsets into the merged document
/// text, so a chunk can always be traced back to the exact characters it came from and a block is
/// always exactly <c>documentText[StartChar..EndChar]</c>.
/// </summary>
public class DocumentBlock
{
    public BlockKind Kind { get; init; }

    /// <summary>Raw markdown of the block, identical to the slice of the document text.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Absolute start offset in the merged document text (inclusive).</summary>
    public int StartChar { get; init; }

    /// <summary>Absolute end offset in the merged document text (exclusive).</summary>
    public int EndChar { get; init; }

    public int? PageNumber { get; init; }

    /// <summary>Heading level (1..6) for <see cref="BlockKind.Heading"/>, 0 otherwise.</summary>
    public int Level { get; init; }

    /// <summary>Nearest preceding heading, kept as retrieval context for the chunks of this block.</summary>
    public string? Section { get; init; }

    public int Length => EndChar - StartChar;
}
