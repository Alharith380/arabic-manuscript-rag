using FluentAssertions;
using ManuscriptRag.Application.Services;
using ManuscriptRag.Domain.Entities;
using Xunit;

namespace ManuscriptRag.Application.Tests;

public class MarkdownBlockParserTests
{
    private readonly MarkdownBlockParser _parser = new();

    [Fact]
    public void Parse_OnAManuscriptPage_ProducesTheExpectedKinds()
    {
        var blocks = _parser.Parse(Fixtures.ArabicPage);

        blocks.Select(block => block.Kind).Should().Equal(
            BlockKind.Heading,
            BlockKind.Heading,
            BlockKind.Paragraph,
            BlockKind.Quote,
            BlockKind.Table,
            BlockKind.List,
            BlockKind.Footnote,
            BlockKind.Artifact,
            BlockKind.Artifact);
    }

    [Fact]
    public void Parse_KeepsEveryBlockAsAnExactSliceOfTheText()
    {
        var markdown = Fixtures.ArabicPage;

        foreach (var block in _parser.Parse(markdown))
        {
            markdown[block.StartChar..block.EndChar].Should().Be(block.Text);
        }
    }

    [Fact]
    public void Parse_StampsPageNumberAndBaseOffset()
    {
        var markdown = Fixtures.ArabicPage;

        var blocks = _parser.Parse(markdown, pageNumber: 3, baseOffset: 500);

        blocks.Should().OnlyContain(block => block.PageNumber == 3);
        blocks[0].StartChar.Should().Be(500);

        foreach (var block in blocks)
        {
            markdown[(block.StartChar - 500)..(block.EndChar - 500)].Should().Be(block.Text);
        }
    }

    [Fact]
    public void Parse_ReadsHeadingLevelsAndPropagatesTheSection()
    {
        var blocks = _parser.Parse(Fixtures.ArabicPage);

        blocks[0].Level.Should().Be(1);
        blocks[0].Section.Should().Be("كتاب الطهارة");
        blocks[1].Level.Should().Be(2);

        blocks.Single(block => block.Kind == BlockKind.Paragraph)
            .Section.Should().Be("باب المياه");
    }

    [Fact]
    public void Parse_GroupsWrappedLinesIntoASingleParagraph()
    {
        var blocks = _parser.Parse("سطر أول في الفقرة\nسطر ثان في الفقرة\nسطر ثالث في الفقرة");

        blocks.Should().ContainSingle();
        blocks[0].Kind.Should().Be(BlockKind.Paragraph);
        blocks[0].Text.Should().Contain("سطر ثالث");
    }

    [Fact]
    public void Parse_DetectsTheWholeTableAsOneBlock()
    {
        var table = _parser.Parse(Fixtures.ArabicPage).Single(block => block.Kind == BlockKind.Table);

        table.Text.Split('\n').Should().HaveCount(4);
        table.Text.Should().StartWith("|");
        table.Text.Should().Contain("| --- | --- | --- |");
    }

    [Fact]
    public void Parse_TreatsRulesPageNumbersAndImagesAsArtifacts()
    {
        var blocks = _parser.Parse("---\n\n12\n\n![img-0.jpeg](img-0.jpeg)\n");

        blocks.Should().OnlyContain(block => block.Kind == BlockKind.Artifact);
    }

    [Fact]
    public void Parse_DetectsFootnoteMarkers()
    {
        var blocks = _parser.Parse("[^1]: أخرجه أبو داود.\n\n(1) تعليق في الهامش.");

        blocks.Should().HaveCount(2);
        blocks.Should().OnlyContain(block => block.Kind == BlockKind.Footnote);
    }

    [Fact]
    public void Parse_TreatsMarginalNotesAsQuotes()
    {
        var blocks = _parser.Parse("> هامش: تعليق على المتن.\n> تكملة التعليق.");

        blocks.Should().ContainSingle();
        blocks[0].Kind.Should().Be(BlockKind.Quote);
    }

    [Fact]
    public void Parse_TreatsFencedBlocksAsOther()
    {
        var blocks = _parser.Parse("```\nم = ط × ع\n```\n\nنص بعد المعادلة.");

        blocks[0].Kind.Should().Be(BlockKind.Other);
        blocks[1].Kind.Should().Be(BlockKind.Paragraph);
    }

    [Fact]
    public void Parse_HandlesCrlfLineEndings()
    {
        var lf = Fixtures.ArabicPage.Replace("\r\n", "\n");
        var crlf = lf.Replace("\n", "\r\n");

        var blocks = _parser.Parse(crlf);

        blocks.Select(block => block.Kind)
            .Should().Equal(_parser.Parse(lf).Select(block => block.Kind));

        foreach (var block in blocks)
        {
            crlf[block.StartChar..block.EndChar].Should().Be(block.Text);
        }
    }

    [Fact]
    public void Parse_ToleratesRepeatedCarriageReturns()
    {
        var lf = Fixtures.ArabicPage.Replace("\r\n", "\n");
        var messy = lf.Replace("\n", "\r\r\n");

        var blocks = _parser.Parse(messy);

        blocks.Select(block => block.Kind)
            .Should().Equal(_parser.Parse(lf).Select(block => block.Kind));

        blocks.Should().OnlyContain(block => !block.Text.EndsWith('\r'));

        foreach (var block in blocks)
        {
            messy[block.StartChar..block.EndChar].Should().Be(block.Text);
        }
    }

    [Fact]
    public void Parse_OnEmptyMarkdown_ReturnsNothing()
    {
        _parser.Parse(string.Empty).Should().BeEmpty();
        _parser.Parse("   ").Should().BeEmpty();
    }
}
