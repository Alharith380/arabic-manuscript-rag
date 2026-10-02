using ManuscriptRag.Application.Common.Interfaces;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.Services;
using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace ManuscriptRag.Application.UseCases.Chat.SendMessage;

public class SendMessageCommandHandler
    : ICommandHandler<SendMessageCommand, ChatResponseDto>
{
    private readonly RagContextService _ragContext;
    private readonly IChatService _chatService;
    private readonly ILogger<SendMessageCommandHandler> _logger;

    public SendMessageCommandHandler(
        RagContextService ragContext,
        IChatService chatService,
        ILogger<SendMessageCommandHandler> logger)
    {
        _ragContext = ragContext;
        _chatService = chatService;
        _logger = logger;
    }

    public async Task<ChatResponseDto> Handle(SendMessageCommand cmd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.Message))
            throw new Domain.Exceptions.DomainException("Message cannot be empty.");

        var options = _ragContext.Options;

        if (cmd.Message.Length > options.MaxMessageLength)
            throw new Domain.Exceptions.DomainException(
                $"Message exceeds maximum length of {options.MaxMessageLength} characters.");

        _logger.LogInformation("Chat query received: {Length} chars", cmd.Message.Length);

        var context = await _ragContext.BuildAsync(cmd.Message, ct);
        var history = _ragContext.BuildHistory(cmd.History);

        var answer = await _chatService.ChatAsync(context.SystemPrompt, history, cmd.Message, ct);

        var sources = context.Results.Select(r => new SourceDocumentDto(
            DocumentId: r.DocumentId,
            DocumentName: r.DocumentName,
            ChunkIndex: r.ChunkIndex,
            PageNumber: r.PageNumber,
            Score: r.Score,
            TextPreview: r.Text.Length > 200 ? r.Text[..200] + "..." : r.Text,
            BlockKind: r.BlockKind,
            Section: r.Section
        )).ToList();

        _logger.LogInformation(
            "Chat completed. {SourceCount} sources used, answer length: {AnswerLength}",
            sources.Count, answer.Length);

        return new ChatResponseDto(answer, sources);
    }
}
