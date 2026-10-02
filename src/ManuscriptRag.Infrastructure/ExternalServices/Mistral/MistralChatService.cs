using System.Runtime.CompilerServices;
using System.Text.Json;
using ManuscriptRag.Domain.Enums;
using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;
using MistralChatMessage = ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models.ChatMessage;

namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral;

public class MistralChatService : IChatService
{
    private readonly MistralApiClient _client;
    private readonly string _model;

    public MistralChatService(MistralApiClient client, string model = "mistral-small-latest")
    {
        _client = client;
        _model = model;
    }

    public async Task<string> ChatAsync(
        string systemPrompt,
        List<Domain.Entities.ChatMessage> history,
        string userMessage,
        CancellationToken ct = default)
    {
        var messages = BuildMessages(systemPrompt, history, userMessage);

        var request = new ChatRequest
        {
            Model = _model,
            Messages = messages,
            Stream = false
        };

        var response = await _client.PostAsync<ChatResponse>("/v1/chat/completions", request, ct);
        return response.Choices[0].Message.Content;
    }

    public async IAsyncEnumerable<string> ChatStreamAsync(
        string systemPrompt,
        List<Domain.Entities.ChatMessage> history,
        string userMessage,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var messages = BuildMessages(systemPrompt, history, userMessage);

        var request = new ChatRequest
        {
            Model = _model,
            Messages = messages,
            Stream = true
        };

        var stream = await _client.PostStreamAsync("/v1/chat/completions", request, ct);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrEmpty(line) || !line.StartsWith("data: "))
                continue;

            var data = line["data: ".Length..];
            if (data == "[DONE]")
                break;

            var chunk = JsonSerializer.Deserialize<ChatStreamChunk>(data, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var content = chunk is { Choices.Count: > 0 } ? chunk.Choices[0].Delta.Content : null;

            if (content is not null)
                yield return content;
        }
    }

    private static List<MistralChatMessage> BuildMessages(
        string systemPrompt,
        List<Domain.Entities.ChatMessage> history,
        string userMessage)
    {
        var messages = new List<MistralChatMessage>
        {
            new() { Role = "system", Content = systemPrompt }
        };

        foreach (var msg in history)
        {
            messages.Add(new MistralChatMessage
            {
                Role = msg.Role switch
                {
                    MessageRole.User => "user",
                    MessageRole.Assistant => "assistant",
                    MessageRole.System => "system",
                    _ => "user"
                },
                Content = msg.Content
            });
        }

        messages.Add(new MistralChatMessage { Role = "user", Content = userMessage });
        return messages;
    }
}
