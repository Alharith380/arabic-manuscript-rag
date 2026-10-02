using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Skills.Translate;

public class TranslateSkill : Domain.Interfaces.Skills.ISkill
{
    private readonly IChatService _chatService;

    public string Name => "translate";
    public string Description => "Translates text between languages";

    public TranslateSkill(IChatService chatService)
    {
        _chatService = chatService;
    }

    public async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        var targetLanguage = parameters?.GetValueOrDefault("targetLanguage")?.ToString() ?? "en";
        var sourceLanguage = parameters?.GetValueOrDefault("sourceLanguage")?.ToString() ?? "auto";

        var systemPrompt = $"""
            You are a professional translator. Translate the provided text accurately.
            - Source language: {sourceLanguage}
            - Target language: {targetLanguage}
            - Preserve the original meaning and tone
            - Maintain proper grammar and natural flow in the target language
            - For technical terms, provide the translation while keeping the original in parentheses if needed
            """;

        return await _chatService.ChatAsync(systemPrompt, new(), input, ct);
    }
}
