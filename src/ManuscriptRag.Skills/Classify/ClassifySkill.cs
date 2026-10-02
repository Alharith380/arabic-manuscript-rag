using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Skills.Classify;

public class ClassifySkill : Domain.Interfaces.Skills.ISkill
{
    private readonly IChatService _chatService;

    public string Name => "classify";
    public string Description => "Classifies text into predefined categories";

    public ClassifySkill(IChatService chatService)
    {
        _chatService = chatService;
    }

    public async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        var categories = parameters?.GetValueOrDefault("categories")?.ToString()
            ?? "Historical, Religious, Literary, Scientific, Administrative, Personal";

        var language = parameters?.GetValueOrDefault("language")?.ToString() ?? "ar";

        var systemPrompt = $"""
            You are an expert text classifier. Classify the provided text into the most appropriate category.
            - Available categories: {categories}
            - Provide confidence scores for each applicable category
            - Explain the reasoning behind the classification
            - Use {language} for the classification report
            - Consider the context, vocabulary, and style of the text
            """;

        return await _chatService.ChatAsync(systemPrompt, new(), input, ct);
    }
}
