using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Skills.ExtractEntities;

public class ExtractEntitiesSkill : Domain.Interfaces.Skills.ISkill
{
    private readonly IChatService _chatService;

    public string Name => "extract-entities";
    public string Description => "Extracts named entities (people, places, dates, organizations) from text";

    public ExtractEntitiesSkill(IChatService chatService)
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
            You are an expert in Named Entity Recognition (NER). Extract all named entities from the provided text.
            - Identify and categorize entities: PERSON, LOCATION, DATE, ORGANIZATION, EVENT, TITLE
            - Present results in a structured format
            - Use {language} for descriptions
            - Group entities by category
            - If the text is in manuscript/historical format, pay special attention to dates in various calendar systems
            """;

        return await _chatService.ChatAsync(systemPrompt, new(), input, ct);
    }
}
