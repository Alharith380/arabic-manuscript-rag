using ManuscriptRag.Application.UseCases.Chat.SendMessage;

namespace ManuscriptRag.API.Models.Requests;

public class SendMessageRequest
{
    public string Message { get; set; } = string.Empty;
    public List<ChatMessageDto> History { get; set; } = new();
}
