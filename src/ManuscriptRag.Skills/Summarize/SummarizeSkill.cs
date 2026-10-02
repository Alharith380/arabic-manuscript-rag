using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Skills.Summarize;

public class SummarizeSkill : Domain.Interfaces.Skills.ISkill
{
    private readonly IChatService _chatService;

    public string Name => "summarize";
    public string Description => "Summarizes the provided text into key points";

    public SummarizeSkill(IChatService chatService)
    {
        _chatService = chatService;
    }

    public async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        var language = parameters?.GetValueOrDefault("language")?.ToString() ?? "ar";

        var systemPrompt = $"""
            You are a summarization expert. Analyze the provided text and create a concise summary.
            - Extract the key points and main ideas
            - Provide the summary in {language}
            - Keep the summary clear and well-structured
            - Highlight important facts and conclusions
            """;

        return await _chatService.ChatAsync(systemPrompt, new(), input, ct);
    }
}
