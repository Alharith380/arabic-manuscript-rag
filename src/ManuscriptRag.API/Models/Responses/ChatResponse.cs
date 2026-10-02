using ManuscriptRag.Application.UseCases.Chat.SendMessage;

namespace ManuscriptRag.API.Models.Responses;

public record ChatResponse(
    string Answer,
    List<SourceDocumentDto> Sources
);
