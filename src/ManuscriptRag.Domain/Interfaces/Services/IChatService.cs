namespace ManuscriptRag.Domain.Interfaces.Services;

public interface IChatService
{
    Task<string> ChatAsync(
        string systemPrompt,
        List<Domain.Entities.ChatMessage> history,
        string userMessage,
        CancellationToken ct = default);

    IAsyncEnumerable<string> ChatStreamAsync(
        string systemPrompt,
        List<Domain.Entities.ChatMessage> history,
        string userMessage,
        CancellationToken ct = default);
}
