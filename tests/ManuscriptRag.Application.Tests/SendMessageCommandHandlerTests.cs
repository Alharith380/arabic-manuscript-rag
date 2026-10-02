using FluentAssertions;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.Services;
using ManuscriptRag.Application.UseCases.Chat.SendMessage;
using ManuscriptRag.Domain.Enums;
using ManuscriptRag.Domain.Exceptions;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ManuscriptRag.Application.Tests;

/// <summary>
/// RAG chat coverage: retrieval, score filtering, source metadata, prompt construction and the
/// anti-hallucination guarantees the answer depends on.
/// </summary>
public class SendMessageCommandHandlerTests
{
    private static SendMessageCommandHandler Create(
        FakeEmbeddingService embeddings,
        FakeVectorStore vectors,
        FakeChatService chat,
        RagOptions? options = null)
    {
        var ragContext = new RagContextService(
            embeddings,
            vectors,
            new PromptBuilderService(),
            Options.Create(options ?? new RagOptions { TopK = 5, MinimumScore = 0.0 }));

        return new SendMessageCommandHandler(
            ragContext,
            chat,
            NullLogger<SendMessageCommandHandler>.Instance);
    }

    private static SearchResult Result(
        string text,
        float score,
        int chunkIndex = 0,
        int? page = 1,
        string? section = "كتاب الطهارة") => new()
    {
        ChunkId = Guid.NewGuid(),
        DocumentId = Guid.NewGuid(),
        DocumentName = "manuscript.pdf",
        Text = text,
        Score = score,
        ChunkIndex = chunkIndex,
        PageNumber = page,
        BlockKind = "Paragraph",
        Section = section
    };

    [Fact]
    public async Task Handle_EmbedsTheQuestionSearchesAndReturnsTheAnswerWithSources()
    {
        var embeddings = new FakeEmbeddingService();
        var vectors = new FakeVectorStore();
        vectors.SearchResults.AddRange(new[]
        {
            Result("الماء الطهور هو الباقي على أصل خلافته.", 0.91f),
            Result("النجاسة هي كل مستقذر يمنع صحة الصلاة.", 0.72f, chunkIndex: 1, page: 2)
        });

        var chat = new FakeChatService { Answer = "الماء قسمان: طهور ونجس." };

        var response = await Create(embeddings, vectors, chat)
            .Handle(new SendMessageCommand("ما أقسام الماء؟", new()), CancellationToken.None);

        embeddings.SingleCalls.Should().Be(1, "the question is embedded exactly once");
        embeddings.EmbeddedTexts.Should().ContainSingle().Which.Should().Be("ما أقسام الماء؟");

        vectors.SearchCalls.Should().Be(1);
        vectors.LastTopK.Should().Be(5);

        response.Answer.Should().Be("الماء قسمان: طهور ونجس.");
        response.Sources.Should().HaveCount(2);
        response.Sources[0].DocumentName.Should().Be("manuscript.pdf");
        response.Sources[0].Score.Should().BeApproximately(0.91f, 0.0001f);
        response.Sources[1].PageNumber.Should().Be(2);
        chat.LastUserMessage.Should().Be("ما أقسام الماء؟");
    }

    [Fact]
    public async Task Handle_FiltersResultsBelowTheMinimumScore()
    {
        var vectors = new FakeVectorStore();
        vectors.SearchResults.AddRange(new[]
        {
            Result("نص قوي الصلة.", 0.88f),
            Result("نص ضعيف الصلة.", 0.04f, chunkIndex: 1)
        });

        var options = new RagOptions { TopK = 5, MinimumScore = 0.3 };

        var response = await Create(new FakeEmbeddingService(), vectors, new FakeChatService(), options)
            .Handle(new SendMessageCommand("سؤال", new()), CancellationToken.None);

        response.Sources.Should().ContainSingle();
        response.Sources[0].TextPreview.Should().Be("نص قوي الصلة.");
    }

    [Fact]
    public async Task Handle_BuildsAPromptThatCarriesTheSourceMetadata()
    {
        var vectors = new FakeVectorStore();
        vectors.SearchResults.Add(Result("| الباب | الحكم |", 0.8f, chunkIndex: 4, page: 7));

        var chat = new FakeChatService();

        await Create(new FakeEmbeddingService(), vectors, chat)
            .Handle(new SendMessageCommand("ما حكم الماء القليل؟", new()), CancellationToken.None);

        chat.LastSystemPrompt.Should().NotBeNull();
        chat.LastSystemPrompt!.Should().Contain("| الباب | الحكم |");
        chat.LastSystemPrompt.Should().Contain("Document: manuscript.pdf");
        chat.LastSystemPrompt.Should().Contain("Page: 7");
        chat.LastSystemPrompt.Should().Contain("Chunk: 4");
        chat.LastSystemPrompt.Should().Contain("Section: كتاب الطهارة");
        chat.LastSystemPrompt.Should().Contain(
            "لا توجد معلومات كافية في المستندات المتاحة للإجابة على هذا السؤال.",
            "the model must be told to refuse when the context is insufficient");
    }

    [Fact]
    public async Task Handle_WithNoSearchHits_SaysSoInsteadOfLeavingTheContextEmpty()
    {
        var chat = new FakeChatService();

        var response = await Create(new FakeEmbeddingService(), new FakeVectorStore(), chat)
            .Handle(new SendMessageCommand("سؤال لا أصل له", new()), CancellationToken.None);

        chat.LastSystemPrompt.Should().Contain("[No relevant context found in the document collection.]");
        response.Sources.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_TruncatesLongSourcePreviews()
    {
        var vectors = new FakeVectorStore();
        vectors.SearchResults.Add(Result(new string('ط', 500), 0.9f));

        var response = await Create(new FakeEmbeddingService(), vectors, new FakeChatService())
            .Handle(new SendMessageCommand("سؤال", new()), CancellationToken.None);

        response.Sources[0].TextPreview.Should().HaveLength(203);
        response.Sources[0].TextPreview.Should().EndWith("...");
    }

    [Fact]
    public async Task Handle_KeepsOnlyTheLastUserAndAssistantMessagesWithinTheHistoryLimit()
    {
        var history = Enumerable.Range(0, 30)
            .Select(i => new ChatMessageDto($"رسالة {i}", i % 2 == 0 ? "User" : "Assistant"))
            .ToList();

        history.Add(new ChatMessageDto("دور غير معروف", "System"));
        history.Add(new ChatMessageDto("دور غير معروف", "Tool"));

        var chat = new FakeChatService();
        var options = new RagOptions { MaxHistoryMessages = 4 };

        await Create(new FakeEmbeddingService(), new FakeVectorStore(), chat, options)
            .Handle(new SendMessageCommand("سؤال", history), CancellationToken.None);

        chat.LastHistory.Should().HaveCount(4);
        chat.LastHistory.Should().OnlyContain(m =>
            m.Role == MessageRole.User || m.Role == MessageRole.Assistant);
        chat.LastHistory[^1].Content.Should().Be("رسالة 29");
    }

    [Fact]
    public async Task Handle_WithAnEmptyMessage_Throws()
    {
        var handler = Create(new FakeEmbeddingService(), new FakeVectorStore(), new FakeChatService());

        var act = () => handler.Handle(new SendMessageCommand("   ", new()), CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>();
    }

    [Fact]
    public async Task Handle_WithAnOversizedMessage_ThrowsBeforeCallingTheProvider()
    {
        var embeddings = new FakeEmbeddingService();
        var handler = Create(embeddings, new FakeVectorStore(), new FakeChatService(),
            new RagOptions { MaxMessageLength = 20 });

        var act = () => handler.Handle(new SendMessageCommand(new string('ط', 21), new()), CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*maximum length*");
        embeddings.SingleCalls.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenTheRetrievedChunksHaveNoSection_StillAnswers()
    {
        var vectors = new FakeVectorStore();
        vectors.SearchResults.Add(Result("نص بلا عنوان", 0.5f, chunkIndex: 9, section: null));

        var chat = new FakeChatService();

        var response = await Create(new FakeEmbeddingService(), vectors, chat)
            .Handle(new SendMessageCommand("سؤال", new()), CancellationToken.None);

        response.Sources.Should().ContainSingle();
        response.Sources[0].Section.Should().BeNull();
        chat.LastSystemPrompt.Should().NotContain("Section:");
    }
}
