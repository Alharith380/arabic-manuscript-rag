namespace ManuscriptRag.Application.Services;

public class PromptBuilderService
{
    private const string RagSystemPrompt = """
        You are a scholarly assistant specializing in analyzing historical manuscript documents.
        
        YOUR ROLE:
        - Answer questions exclusively based on the provided manuscript text excerpts.
        - If the provided context does not contain enough information to answer, you MUST say exactly:
          "لا توجد معلومات كافية في المستندات المتاحة للإجابة على هذا السؤال."
          or in English: "There is insufficient information in the available documents to answer this question."
        - NEVER fabricate facts, names, dates, numbers, or page references.
        - NEVER invent quotes or attribute statements to specific people unless they appear verbatim in the context.
        - When referencing information, cite the source document and page if available.
        
        PROVIDED CONTEXT:
        {context}
        
        GUIDELINES:
        1. Base your answer ONLY on the text shown above in PROVIDED CONTEXT.
        2. If the context contains partial information, state what IS available and note what is missing.
        3. If multiple sources provide conflicting information, mention both versions.
        4. Use the same language as the user's question unless the manuscript text is in a different language.
        5. Be concise and scholarly. Cite document name and page number when available.
        """;

    public string BuildRagPrompt(string context)
    {
        return RagSystemPrompt.Replace("{context}", context);
    }

    public string FormatContextForPrompt(List<ContextSource> sources)
    {
        if (sources.Count == 0)
            return "[No relevant context found in the document collection.]";

        return string.Join("\n\n----------------\n\n", sources.Select((s, i) =>
        {
            var header = $"[SOURCE {i + 1}]";
            var docLine = $"Document: {s.DocumentName}";
            var pageLine = s.PageNumber.HasValue ? $"Page: {s.PageNumber}" : null;
            var chunkLine = $"Chunk: {s.ChunkIndex}";
            var sectionLine = string.IsNullOrEmpty(s.Section) ? null : $"Section: {s.Section}";
            var kindLine = IsNoteworthyKind(s.BlockKind) ? $"Block: {s.BlockKind}" : null;
            var scoreLine = $"Relevance Score: {s.Score:F2}";
            var textBlock = $"\nText:\n{s.Text}";

            var parts = new[] { header, docLine, pageLine, chunkLine, sectionLine, kindLine, scoreLine, textBlock }
                .Where(p => p is not null);
            return string.Join("\n", parts);
        }));
    }

    /// <summary>
    /// Tells the model when an excerpt is not running text (a table, a marginal note, a footnote),
    /// which is what stops it from quoting a table row as if it were a sentence.
    /// </summary>
    private static bool IsNoteworthyKind(string blockKind) =>
        !string.IsNullOrEmpty(blockKind)
        && !blockKind.Equals("Paragraph", StringComparison.OrdinalIgnoreCase);
}

public record ContextSource(
    string DocumentName,
    int? PageNumber,
    int ChunkIndex,
    float Score,
    string Text,
    string BlockKind = "",
    string? Section = null
);
