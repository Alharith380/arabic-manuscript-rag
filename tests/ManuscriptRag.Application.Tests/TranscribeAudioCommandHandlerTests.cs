using FluentAssertions;
using ManuscriptRag.Application.UseCases.Audio.TranscribeAudio;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ManuscriptRag.Application.Tests;

/// <summary>
/// Voice path coverage: transcription, persistence of the transcript and the optional semantic
/// search that follows it.
/// </summary>
public class TranscribeAudioCommandHandlerTests
{
    private static TranscribeAudioCommandHandler Create(
        FakeAudioTranscriptionService transcription,
        FakeEmbeddingService embeddings,
        FakeVectorStore vectors,
        FakeTranscriptRepository transcripts)
    {
        return new TranscribeAudioCommandHandler(
            transcription,
            embeddings,
            vectors,
            transcripts,
            NullLogger<TranscribeAudioCommandHandler>.Instance);
    }

    private static TranscribeAudioCommand Command(bool search = true, int topK = 5) =>
        new("lecture.mp3", "audio/mpeg", new MemoryStream(new byte[] { 1, 2, 3 }), search, topK);

    [Fact]
    public async Task Handle_WithoutSearch_PersistsTheTranscriptAndStops()
    {
        var transcripts = new FakeTranscriptRepository();
        var embeddings = new FakeEmbeddingService();
        var vectors = new FakeVectorStore();
        var transcription = new FakeAudioTranscriptionService();

        var result = await Create(transcription, embeddings, vectors, transcripts)
            .Handle(Command(search: false), CancellationToken.None);

        result.TranscribedText.Should().Be("نص صوتي");
        result.Language.Should().Be("ar");
        result.SearchResults.Should().BeNull();
        transcription.LastFileName.Should().Be("lecture.mp3");

        transcripts.Saved.Should().ContainSingle();
        transcripts.Saved[0].Text.Should().Be("نص صوتي");
        transcripts.Saved[0].Language.Should().Be("ar");
        transcripts.Saved[0].DurationSeconds.Should().Be(12.5);
        transcripts.Saved[0].MimeType.Should().Be("audio/mpeg");

        embeddings.SingleCalls.Should().Be(0, "no search was requested");
        vectors.SearchCalls.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithSearch_EmbedsTheTranscriptAndReturnsMatchingChunks()
    {
        var transcripts = new FakeTranscriptRepository();
        var vectors = new FakeVectorStore();
        vectors.SearchResults.Add(new SearchResult
        {
            DocumentId = Guid.NewGuid(),
            DocumentName = "manuscript.pdf",
            Text = "الماء الطهور هو الباقي على أصل خلافته.",
            Score = 0.77f,
            ChunkIndex = 3,
            PageNumber = 5
        });

        var embeddings = new FakeEmbeddingService();

        var result = await Create(new FakeAudioTranscriptionService(), embeddings, vectors, transcripts)
            .Handle(Command(topK: 3), CancellationToken.None);

        embeddings.SingleCalls.Should().Be(1);
        embeddings.EmbeddedTexts.Should().ContainSingle().Which.Should().Be("نص صوتي");

        vectors.SearchCalls.Should().Be(1);
        vectors.LastTopK.Should().Be(3);

        result.SearchResults.Should().ContainSingle();
        result.SearchResults![0].DocumentName.Should().Be("manuscript.pdf");
        result.SearchResults[0].PageNumber.Should().Be(5);
        result.SearchResults[0].Score.Should().BeApproximately(0.77, 0.0001);

        transcripts.Saved.Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_WhenNothingWasTranscribed_DoesNotStoreAnEmptyTranscript()
    {
        var transcripts = new FakeTranscriptRepository();
        var vectors = new FakeVectorStore();
        var transcription = new FakeAudioTranscriptionService
        {
            Result = new TranscriptionResult { Text = "   ", Language = "ar", DurationSeconds = 0 }
        };

        var result = await Create(transcription, new FakeEmbeddingService(), vectors, transcripts)
            .Handle(Command(), CancellationToken.None);

        result.TranscribedText.Should().Be("   ");
        transcripts.Saved.Should().BeEmpty();
        vectors.SearchCalls.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenNoChunkMatches_ReturnsTheTranscriptWithAnEmptyResultList()
    {
        var transcripts = new FakeTranscriptRepository();

        var result = await Create(
                new FakeAudioTranscriptionService(),
                new FakeEmbeddingService(),
                new FakeVectorStore(),
                transcripts)
            .Handle(Command(), CancellationToken.None);

        result.SearchResults.Should().NotBeNull().And.BeEmpty();
        transcripts.Saved.Should().ContainSingle();
    }
}
