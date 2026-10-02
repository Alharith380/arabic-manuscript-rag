using FluentAssertions;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.Services;
using ManuscriptRag.Application.UseCases.Documents.ProcessImage;
using ManuscriptRag.Domain.Enums;
using ManuscriptRag.Domain.Exceptions;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ManuscriptRag.Application.Tests;

/// <summary>
/// End to end coverage of the document pipeline (pre-process -> OCR -> blocks -> chunks ->
/// embeddings -> vector store -> database) with doubles for every external port, so the whole
/// ordered sequence is verified without calling Mistral.
/// </summary>
public class ProcessImageCommandHandlerTests
{
    private const string PageOne = """
# كتاب الطهارة

## باب المياه

قال المؤلف رحمه الله: الماء الطهور هو الباقي على أصل خلافته، وقد ذكر الفقهاء أن الماء قسمان: طهور ونجس.

> هامش: قوله «الباقي على أصل خلافته» أي لم يتغير بأحد الأوصاف.

| الباب | الحكم | الدليل |
| --- | --- | --- |
| الماء القليل | ينجس بالملاقاة | حديث القلتين |

[^1]: أخرجه أبو داود.

---
12
""";

    private const string PageTwo = """
## باب النجاسات

النجاسة هي كل مستقذر يمنع صحة الصلاة.
""";

    private sealed class Harness
    {
        public FakeDocumentRepository Documents { get; } = new();
        public FakeChunkRepository Chunks { get; } = new();
        public FakeVectorStore Vectors { get; } = new();
        public FakeEmbeddingService Embeddings { get; } = new();
        public FakeFileStorage Storage { get; } = new();
        public ProcessImageCommandHandler Handler { get; }

        public Harness(FakeOcrService ocr, IImagePreprocessor preprocessor, int chunkSize = 500, int overlap = 50)
        {
            var options = Options.Create(new ChunkingOptions { ChunkSize = chunkSize, Overlap = overlap });

            Handler = new ProcessImageCommandHandler(
                Documents,
                Chunks,
                preprocessor,
                ocr,
                Embeddings,
                Vectors,
                Storage,
                new ChunkingService(options.Value),
                new MarkdownBlockParser(),
                options,
                NullLogger<ProcessImageCommandHandler>.Instance);
        }
    }

    private static ProcessImageCommand Command(string fileName = "page.png") =>
        new(fileName, "image/png", new byte[] { 1, 2, 3, 4 });

    [Fact]
    public async Task Handle_OnATwoPageManuscript_ChunksBlocksStoresVectorsAndCompletesTheDocument()
    {
        var ocr = new FakeOcrService(PageOne, PageTwo);
        var harness = new Harness(ocr, new FakeImagePreprocessor("page-1", "page-2"));

        var result = await harness.Handler.Handle(Command(), CancellationToken.None);

        ocr.Calls.Should().Be(2, "one OCR call per logical page");

        result.Status.Should().Be(DocumentStatusDto.Completed);
        result.ChunkCount.Should().BeGreaterThan(0);
        result.ExtractedText.Should().Contain("النجاسة", "the text of both pages is merged");

        var document = await harness.Documents.GetByIdAsync(result.DocumentId);
        document.Should().NotBeNull();
        document!.Status.Should().Be(DocumentStatus.Completed);
        document.FailureReason.Should().BeNull();
        document.ProcessedAt.Should().NotBeNull();
        document.ImagePath.Should().NotBeEmpty();
        harness.Storage.Files.Should().ContainKey(document.ImagePath, "the source file is kept for re-processing");
        document.Chunks.Should().HaveCount(result.ChunkCount);

        harness.Embeddings.BatchCalls.Should().Be(1, "chunks are embedded in one batch");
        harness.Embeddings.Batches.Single().Should().HaveCount(result.ChunkCount);
        harness.Chunks.Saved.Should().HaveCount(result.ChunkCount);
        harness.Chunks.Saved.Select(c => c.ChunkIndex).Should().BeInAscendingOrder();
        harness.Vectors.Points.Should().HaveCount(result.ChunkCount);
    }

    [Fact]
    public async Task Handle_KeepsEveryChunkAnchoredToTheStoredTextAndToItsPage()
    {
        var harness = new Harness(new FakeOcrService(PageOne, PageTwo), new FakeImagePreprocessor("p1", "p2"));

        var result = await harness.Handler.Handle(Command(), CancellationToken.None);
        var merged = result.ExtractedText;

        foreach (var chunk in harness.Chunks.Saved)
        {
            chunk.StartChar.Should().BeGreaterOrEqualTo(0);
            chunk.EndChar.Should().BeLessOrEqualTo(merged.Length);

            // A table continuation starts with the repeated header row, hence EndsWith instead of Be.
            var slice = merged[chunk.StartChar..chunk.EndChar].Trim();
            chunk.Text.Should().EndWith(slice);
            chunk.Embedding.Should().NotBeEmpty();
        }

        harness.Chunks.Saved.Select(c => c.PageNumber).Should().Contain(2, "page two is stamped on its own chunks");
        harness.Chunks.Saved.Should().OnlyContain(c => c.PageNumber == 1 || c.PageNumber == 2);
    }

    [Fact]
    public async Task Handle_PublishesStructuralMetadataForEveryVector()
    {
        var harness = new Harness(new FakeOcrService(PageOne, PageTwo), new FakeImagePreprocessor("p1", "p2"));

        var result = await harness.Handler.Handle(Command("manuscript.png"), CancellationToken.None);
        var vectors = harness.Vectors.Points.Values;

        vectors.Should().HaveCount(result.ChunkCount);
        vectors.Should().OnlyContain(v => v["documentId"] == result.DocumentId.ToString());
        vectors.Should().OnlyContain(v => v["documentName"] == "manuscript.png");
        vectors.Should().OnlyContain(v => v.ContainsKey("pageNumber") && v.ContainsKey("chunkIndex"));
        vectors.Should().OnlyContain(v => v["section"].Length > 0, "every chunk inherits its nearest heading");

        vectors.Select(v => v["blockKind"]).Should().Contain(new[] { "Table", "Quote", "Footnote", "Paragraph" });
        vectors.Select(v => v["blockKind"]).Should().NotContain("Artifact", "rules and page numbers are not indexed");
        vectors.Select(v => v["blockKind"]).Should().NotContain("Heading");

        // A table chunk travels alone, so a marginal note can never bleed into it.
        foreach (var table in vectors.Where(v => v["blockKind"] == "Table"))
            table["text"].Should().NotContain("هامش");
    }

    [Fact]
    public async Task Handle_WithTheSameContentTwice_ReturnsTheFirstDocumentWithoutReprocessing()
    {
        var ocr = new FakeOcrService(PageOne, PageTwo);
        var harness = new Harness(ocr, new FakeImagePreprocessor("p1", "p2"));
        var command = Command();

        var first = await harness.Handler.Handle(command, CancellationToken.None);
        var second = await harness.Handler.Handle(command, CancellationToken.None);

        second.DocumentId.Should().Be(first.DocumentId);
        second.Status.Should().Be(DocumentStatusDto.Completed);
        second.ChunkCount.Should().Be(first.ChunkCount);
        second.ExtractedText.Should().Be(first.ExtractedText);

        ocr.Calls.Should().Be(2, "the duplicate is detected by content hash before any OCR call");
        harness.Vectors.Points.Should().HaveCount(first.ChunkCount);
        harness.Embeddings.BatchCalls.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenTheOcrReturnsNoText_MarksTheDocumentAsFailed()
    {
        var harness = new Harness(new FakeOcrService("   "), new FakeImagePreprocessor("p1"));

        var result = await harness.Handler.Handle(Command("blank.png"), CancellationToken.None);

        result.Status.Should().Be(DocumentStatusDto.Failed);
        result.ExtractedText.Should().BeEmpty();
        result.ChunkCount.Should().Be(0);

        var document = await harness.Documents.GetByIdAsync(result.DocumentId);
        document!.Status.Should().Be(DocumentStatus.Failed);
        document.FailureReason.Should().Be("OCR returned empty text.");

        harness.Embeddings.BatchCalls.Should().Be(0);
        harness.Vectors.Points.Should().BeEmpty();
        harness.Chunks.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenTheProviderFails_RecordsTheReasonAndRethrows()
    {
        var ocr = new FakeOcrService(PageOne)
        {
            Failure = new InvalidOperationException("mistral 401: invalid api key")
        };

        var harness = new Harness(ocr, new FakeImagePreprocessor("p1"));

        var act = () => harness.Handler.Handle(Command(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*invalid api key*");

        var documents = await harness.Documents.GetAllAsync();
        documents.Should().ContainSingle();
        documents[0].Status.Should().Be(DocumentStatus.Failed, "a document must never stay stuck in Processing");
        documents[0].FailureReason.Should().Be("mistral 401: invalid api key");
        harness.Vectors.Points.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenOnlyPageArtifactsRemain_FallsBackToPlainTextChunking()
    {
        var harness = new Harness(new FakeOcrService("---\n12"), new FakeImagePreprocessor("p1"));

        var result = await harness.Handler.Handle(Command(), CancellationToken.None);

        result.Status.Should().Be(DocumentStatusDto.Completed);
        result.ChunkCount.Should().BeGreaterThan(0);
        harness.Chunks.Saved.Should().OnlyContain(c => c.PageNumber == null);
        harness.Chunks.Saved.Select(c => c.Text).Should().Contain(t => t.Contains("12"));
    }

    [Fact]
    public async Task Handle_WithAnEmptyFileName_Throws()
    {
        var harness = new Harness(new FakeOcrService(PageOne), new FakeImagePreprocessor("p1"));

        var act = () => harness.Handler.Handle(Command("   "), CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>();
        harness.Documents.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenTheProviderRejectsTheKey_MarksTheDocumentAsFailedWithTheReason()
    {
        var ocr = new FakeOcrService(PageOne) { Failure = new ApiKeyNotConfiguredException() };

        var harness = new Harness(ocr, new FakeImagePreprocessor("p1"));

        var act = () => harness.Handler.Handle(Command(), CancellationToken.None);

        await act.Should().ThrowAsync<ApiKeyNotConfiguredException>();

        var documents = await harness.Documents.GetAllAsync();
        documents.Should().ContainSingle();
        documents[0].Status.Should().Be(
            DocumentStatus.Failed,
            "a rejected API key is a processing failure like any other, not a stuck document");
        documents[0].FailureReason.Should().Contain("API key is not configured");
    }

    [Fact]
    public async Task Handle_WhenTheFirstUploadFailed_ReportsTheFailureForTheDuplicate()
    {
        var ocr = new FakeOcrService(PageOne) { Failure = new InvalidOperationException("provider down") };
        var harness = new Harness(ocr, new FakeImagePreprocessor("p1"));
        var command = Command();

        var act = () => harness.Handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();

        var second = await harness.Handler.Handle(command, CancellationToken.None);

        second.Status.Should().Be(DocumentStatusDto.Failed, "a stored document reports its real status");
        second.ChunkCount.Should().Be(0);
        ocr.Calls.Should().Be(1, "the duplicate never reaches the provider again");
    }
}
