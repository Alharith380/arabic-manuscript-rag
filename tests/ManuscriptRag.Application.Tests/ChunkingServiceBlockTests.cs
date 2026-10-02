using FluentAssertions;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.Services;
using ManuscriptRag.Domain.Entities;
using Xunit;

namespace ManuscriptRag.Application.Tests;

public class ChunkingServiceBlockTests
{
    private static ChunkingService CreateService(int chunkSize = 500, int overlap = 50) =>
        new(new ChunkingOptions { ChunkSize = chunkSize, Overlap = overlap });

    private static List<DocumentBlock> Parse(string markdown, int? pageNumber = 1) =>
        new MarkdownBlockParser().Parse(markdown, pageNumber);

    [Fact]
    public void SplitBlocks_OnAManuscriptPage_KeepsTheKindsSeparate()
    {
        var blocks = Parse(Fixtures.ArabicPage);

        var chunks = CreateService().SplitBlocks(Fixtures.ArabicPage, blocks);

        chunks.Should().NotBeEmpty();
        chunks.Should().OnlyContain(chunk => chunk.Kind != BlockKind.Artifact);

        // No chunk mixes a table row with running text.
        foreach (var chunk in chunks.Where(chunk => chunk.Text.Contains('|')))
        {
            chunk.Text.Split('\n').Should().OnlyContain(line => line.TrimStart().StartsWith('|'));
        }

        chunks.Single(chunk => chunk.Kind == BlockKind.Quote).Text.Should().NotContain("طهور ونجس");
        chunks.Single(chunk => chunk.Kind == BlockKind.Paragraph).Text.Should().NotContain("هامش");
    }

    [Fact]
    public void SplitBlocks_PrefixesHeadingsAndSetsTheSection()
    {
        var paragraph = CreateService()
            .SplitBlocks(Fixtures.ArabicPage, Parse(Fixtures.ArabicPage))
            .Single(chunk => chunk.Kind == BlockKind.Paragraph);

        paragraph.Text.Should().StartWith("# كتاب الطهارة");
        paragraph.Section.Should().Be("كتاب الطهارة > باب المياه");
    }

    [Fact]
    public void SplitBlocks_DropsPageArtifacts()
    {
        var chunks = CreateService().SplitBlocks(Fixtures.ArabicPage, Parse(Fixtures.ArabicPage));

        chunks.Should().NotContain(chunk => chunk.Text.Trim() == "---");
        chunks.Should().NotContain(chunk => chunk.Text.Trim() == "12");
    }

    [Fact]
    public void SplitBlocks_KeepsOffsetsAnchoredToTheDocumentText()
    {
        const string text = Fixtures.ArabicPage;

        foreach (var chunk in CreateService().SplitBlocks(text, Parse(text)))
        {
            text[chunk.StartChar..chunk.EndChar].Trim().Should().Be(chunk.Text);
        }
    }

    [Fact]
    public void SplitBlocks_MergesConsecutiveParagraphsUpToChunkSize()
    {
        var text = Fixtures.Paragraphs(3);
        var blocks = Parse(text);

        var merged = CreateService(chunkSize: 2000).SplitBlocks(text, blocks);
        var split = CreateService(chunkSize: 200).SplitBlocks(text, blocks);

        blocks.Should().HaveCount(3);
        merged.Should().ContainSingle();
        merged[0].Kind.Should().Be(BlockKind.Paragraph);
        split.Count.Should().BeGreaterThan(1);
        split.Should().OnlyContain(chunk => chunk.Kind == BlockKind.Paragraph);
    }

    [Fact]
    public void SplitBlocks_SplitsLongTablesAtRowBoundariesAndRepeatsTheHeader()
    {
        var text = Fixtures.LongTable(40);
        var chunks = CreateService(chunkSize: 200, overlap: 20).SplitBlocks(text, Parse(text));

        chunks.Count.Should().BeGreaterThan(1);
        chunks.Should().OnlyContain(chunk => chunk.Kind == BlockKind.Table);

        foreach (var chunk in chunks)
        {
            var lines = chunk.Text.Split('\n');

            lines[0].Should().Be("| المجلد | الصفحة | المسألة |");
            lines[1].Should().Be("| --- | --- | --- |");
            lines.Should().OnlyContain(line => line.StartsWith('|') && line.EndsWith('|'));
            text[chunk.StartChar..chunk.EndChar].Trim().Should().Be(string.Join('\n', lines.Skip(2)));
        }
    }

    [Fact]
    public void SplitBlocks_WithOverlap_KeepsTheOverlapInsideTheSameKind()
    {
        var text = Fixtures.Paragraphs(1);
        var chunks = CreateService(chunkSize: 60, overlap: 15).SplitBlocks(text, Parse(text));

        chunks.Count.Should().BeGreaterThan(1);
        chunks.Should().OnlyContain(chunk => chunk.Kind == BlockKind.Paragraph);
        chunks[1].StartChar.Should().BeLessThan(chunks[0].EndChar);
    }

    [Fact]
    public void SplitBlocks_AcrossTwoPages_KeepsPageNumbersAndOffsets()
    {
        const string pageOne = Fixtures.ArabicPage;
        const string pageTwo = Fixtures.SecondArabicPage;
        var merged = pageOne + "\n\n" + pageTwo;

        var blocks = Parse(pageOne, 1)
            .Concat(Parse(pageTwo, 2).Select(block => new DocumentBlock
            {
                Kind = block.Kind,
                Text = block.Text,
                StartChar = block.StartChar + pageOne.Length + 2,
                EndChar = block.EndChar + pageOne.Length + 2,
                PageNumber = block.PageNumber,
                Level = block.Level,
                Section = block.Section
            }))
            .ToList();

        var chunks = CreateService().SplitBlocks(merged, blocks);

        chunks.Should().OnlyContain(chunk => chunk.PageNumber == 1 || chunk.PageNumber == 2);
        chunks.Where(chunk => chunk.PageNumber == 2).Should().NotBeEmpty();
        chunks.Should().BeInAscendingOrder(chunk => chunk.StartChar);
        chunks.Should().OnlyContain(chunk => chunk.EndChar <= merged.Length);

        foreach (var chunk in chunks.Where(chunk => chunk.Kind != BlockKind.Table))
        {
            merged[chunk.StartChar..chunk.EndChar].Trim().Should().Be(chunk.Text);
        }
    }

    [Fact]
    public void SplitBlocks_WithNothingToIndex_ReturnsNothing()
    {
        CreateService().SplitBlocks(string.Empty, new List<DocumentBlock>()).Should().BeEmpty();
        CreateService().SplitBlocks("---\n12", Parse("---\n12")).Should().BeEmpty();
    }
}
