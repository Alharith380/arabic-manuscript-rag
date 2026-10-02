using ManuscriptRag.Domain.Enums;

namespace ManuscriptRag.Domain.Entities;

public class ChatMessage
{
    public Guid Id { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public MessageRole Role { get; private set; }
    public List<string> Sources { get; private set; } = new();
    public DateTime CreatedAt { get; private set; }

    private ChatMessage() { }

    public static ChatMessage Create(string content, MessageRole role, List<string>? sources = null)
    {
        return new ChatMessage
        {
            Id = Guid.NewGuid(),
            Content = content,
            Role = role,
            Sources = sources ?? new(),
            CreatedAt = DateTime.UtcNow
        };
    }
}
