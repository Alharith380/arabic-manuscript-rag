using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.UseCases.Chat.SendMessage;
using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Enums;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Options;

namespace ManuscriptRag.Application.Services;

/// <summary>
/// Retrieval and prompt building for one question. This is the single implementation shared by the
/// blocking chat use case and the SSE endpoint: the two had drifted apart, and the streaming path
/// silently lost the block-kind / section metadata and accepted unfiltered history.
/// </summary>
public class RagContextService
{
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStoreService _vectorStore;
    private readonly PromptBuilderService _promptBuilder;
    private readonly RagOptions _options;

    public RagContextService(
        IEmbeddingService embeddingService,
        IVectorStoreService vectorStore,
        PromptBuilderService promptBuilder,
        IOptions<RagOptions> options)
    {
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _promptBuilder = promptBuilder;
        _options = options.Value;
    }

    /// <summary>The effective RAG options, so callers validate against the same limits that are applied.</summary>
    public RagOptions Options => _options;

    /// <summary>
    /// Embeds the question, keeps the chunks that pass <see cref="RagOptions.MinimumScore"/> and
    /// builds the grounded prompt from them (with document, page, chunk, section and block kind).
    /// </summary>
    public async Task<RagContext> BuildAsync(string question, CancellationToken ct = default)
    {
        var embedding = await _embeddingService.GenerateEmbeddingAsync(question, ct);
        var results = await _vectorStore.SearchAsync(embedding, _options.TopK, ct);

        var relevant = results
            .Where(result => result.Score >= _options.MinimumScore)
            .ToList();

        var contextSources = relevant
            .Select(result => new ContextSource(
                result.DocumentName,
                result.PageNumber,
                result.ChunkIndex,
                result.Score,
                result.Text,
                result.BlockKind,
                result.Section))
            .ToList();

        var systemPrompt = _promptBuilder.BuildRagPrompt(
            _promptBuilder.FormatContextForPrompt(contextSources));

        return new RagContext(systemPrompt, relevant);
    }

    /// <summary>
    /// Turns the client history into conversation turns. Only user and assistant roles are usable —
    /// a role sent by the client must never be able to replace the RAG system prompt — and only the
    /// last <see cref="RagOptions.MaxHistoryMessages"/> turns are kept.
    /// </summary>
    public List<ChatMessage> BuildHistory(IReadOnlyList<ChatMessageDto>? history)
    {
        if (history is null || history.Count == 0)
            return new List<ChatMessage>();

        return history
            .Select(message => (Message: message, Role: ParseRole(message.Role)))
            .Where(pair => pair.Role is MessageRole.User or MessageRole.Assistant)
            .TakeLast(_options.MaxHistoryMessages)
            .Select(pair => ChatMessage.Create(pair.Message.Content, pair.Role!.Value))
            .ToList();
    }

    /// <summary>Unknown role names are dropped instead of throwing while streaming.</summary>
    private static MessageRole? ParseRole(string role) =>
        Enum.TryParse<MessageRole>(role, ignoreCase: true, out var parsed) ? parsed : null;
}

/// <summary>The grounded system prompt plus the chunks it was built from.</summary>
public record RagContext(string SystemPrompt, List<SearchResult> Results);
