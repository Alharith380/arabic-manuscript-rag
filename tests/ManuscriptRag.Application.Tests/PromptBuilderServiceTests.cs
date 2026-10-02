using FluentAssertions;
using ManuscriptRag.Application.Services;
using Xunit;

namespace ManuscriptRag.Application.Tests;

/// <summary>
/// The prompt is the last line of defence against hallucinated manuscript references, so its
/// formatting and its explicit "insufficient information" instruction are pinned down here.
/// </summary>
public class PromptBuilderServiceTests
{
    private readonly PromptBuilderService _builder = new();

    [Fact]
    public void BuildRagPrompt_InjectsTheContextIntoTheTemplate()
    {
        var prompt = _builder.BuildRagPrompt("سياق تجريبي من المخطوط");

        prompt.Should().Contain("سياق تجريبي من المخطوط");
        prompt.Should().NotContain("{context}");
        prompt.Should().Contain("PROVIDED CONTEXT");
    }

    [Fact]
    public void BuildRagPrompt_KeepsTheRefusalInstructionAndTheNoFabricationRules()
    {
        var prompt = _builder.BuildRagPrompt("سياق");

        prompt.Should().Contain("لا توجد معلومات كافية في المستندات المتاحة للإجابة على هذا السؤال.");
        prompt.Should().Contain("There is insufficient information in the available documents to answer this question.");
        prompt.Should().Contain("NEVER fabricate facts");
        prompt.Should().Contain("Base your answer ONLY on the text shown above");
    }

    [Fact]
    public void FormatContextForPrompt_WithNoSources_StatesThatNoContextWasFound()
    {
        _builder.FormatContextForPrompt(new List<ContextSource>())
            .Should().Be("[No relevant context found in the document collection.]");
    }

    [Fact]
    public void FormatContextForPrompt_NumbersSourcesAndCarriesPageChunkSectionAndScore()
    {
        var context = _builder.FormatContextForPrompt(new List<ContextSource>
        {
            new("book.pdf", 3, 1, 0.5f, "نص أول", "Table", "باب المياه"),
            new("book.pdf", null, 2, 0.25f, "نص ثان")
        });

        context.Should().Contain("[SOURCE 1]").And.Contain("[SOURCE 2]");
        context.Should().Contain("Document: book.pdf");
        context.Should().Contain("Page: 3");
        context.Should().Contain("Chunk: 1");
        context.Should().Contain("Relevance Score: 0.50");
        context.Should().Contain("Block: Table", "a table row must not be quoted as if it were a sentence");
        context.Should().Contain("Section: باب المياه");
        context.Should().Contain("Text:\nنص أول");
    }

    [Fact]
    public void FormatContextForPrompt_OmitsMetadataThatTheBlockDoesNotHave()
    {
        var context = _builder.FormatContextForPrompt(new List<ContextSource>
        {
            new("book.pdf", null, 2, 0.25f, "نص ثان")
        });

        context.Should().NotContain("Page:");
        context.Should().NotContain("Section:");
        context.Should().NotContain("Block:", "Paragraph is the default kind and adds no information");
        context.Should().Contain("Chunk: 2");
    }
}
