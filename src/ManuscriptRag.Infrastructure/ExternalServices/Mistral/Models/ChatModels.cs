namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;

public class ChatRequest
{
    public string Model { get; set; } = "mistral-small-latest";
    public List<ChatMessage> Messages { get; set; } = new();
    public bool Stream { get; set; }
    public float Temperature { get; set; } = 0.7f;
    public int MaxTokens { get; set; } = 4096;
}

public class ChatMessage
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
}

public class ChatResponse
{
    public List<ChatChoice> Choices { get; set; } = new();
    public ChatUsage Usage { get; set; } = new();
}

public class ChatChoice
{
    public int Index { get; set; }
    public ChatMessage Message { get; set; } = new();
    public string FinishReason { get; set; } = string.Empty;
}

public class ChatUsage
{
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
}

public class ChatStreamChunk
{
    public List<ChatStreamChoice> Choices { get; set; } = new();
}

public class ChatStreamChoice
{
    public int Index { get; set; }
    public ChatStreamDelta Delta { get; set; } = new();
    public string FinishReason { get; set; } = string.Empty;
}

public class ChatStreamDelta
{
    public string? Role { get; set; }
    public string? Content { get; set; }
}
