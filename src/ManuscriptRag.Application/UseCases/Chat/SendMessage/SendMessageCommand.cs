using ManuscriptRag.Application.Common.Interfaces;

namespace ManuscriptRag.Application.UseCases.Chat.SendMessage;

public record SendMessageCommand(
    string Message,
    List<ChatMessageDto> History
) : ICommand<ChatResponseDto>;

public record ChatMessageDto(
    string Content,
    string Role
);

public record SourceDocumentDto(
    Guid DocumentId,
    string DocumentName,
    int ChunkIndex,
    int? PageNumber,
    float Score,
    string TextPreview,
    string BlockKind = "",
    string? Section = null
);

public record ChatResponseDto(
    string Answer,
    List<SourceDocumentDto> Sources
);
