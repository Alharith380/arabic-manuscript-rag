using ManuscriptRag.API.Models.Requests;
using ManuscriptRag.Application.UseCases.Chat.SendMessage;
using ManuscriptRag.Application.UseCases.Chat.SearchDocuments;
using ManuscriptRag.Domain.Interfaces.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ManuscriptRag.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> SendMessage(
        [FromBody] SendMessageRequest request,
        [FromServices] ISender sender,
        CancellationToken ct)
    {
        var command = new SendMessageCommand(request.Message, request.History);
        var result = await sender.Send(command, ct);

        return Ok(new Models.Responses.ChatResponse(
            result.Answer,
            result.Sources));
    }

    [HttpPost("search")]
    public async Task<IActionResult> Search(
        [FromBody] SearchRequest request,
        [FromServices] ISender sender,
        CancellationToken ct)
    {
        var query = new SearchQuery(request.Query, request.TopK);
        var result = await sender.Send(query, ct);
        return Ok(result);
    }

    [HttpPost("stream")]
    public async Task StreamMessage(
        [FromBody] SendMessageRequest request,
        [FromServices] IChatService chatService,
        [FromServices] ManuscriptRag.Application.Services.RagContextService ragContext,
        CancellationToken ct)
    {
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        try
        {
            if (string.IsNullOrWhiteSpace(request.Message) ||
                request.Message.Length > ragContext.Options.MaxMessageLength)
            {
                await WriteEventAsync(new { error = "Message is empty or too long." }, ct);
                await Response.WriteAsync("data: [DONE]\n\n", ct);
                await Response.Body.FlushAsync(ct);
                return;
            }

            var context = await ragContext.BuildAsync(request.Message, ct);
            var history = ragContext.BuildHistory(request.History);

            await foreach (var chunk in chatService.ChatStreamAsync(
                               context.SystemPrompt, history, request.Message, ct))
            {
                await WriteEventAsync(new { content = chunk }, ct);
            }

            // The blocking endpoint returns its sources with the answer; the stream sends them last
            // so a client can show attribution without a second request.
            await WriteEventAsync(new { sources = context.Results.Select(ToSourceDto) }, ct);

            await Response.WriteAsync("data: [DONE]\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // Client disconnected - silently close
        }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested)
            {
                await WriteEventAsync(new { error = "Stream error occurred" }, ct);
            }
        }
    }

    /// <summary>Sends one server-sent event, shaped like the JSON of <c>POST /api/chat</c>.</summary>
    private async Task WriteEventAsync(object payload, CancellationToken ct)
    {
        await Response.WriteAsync(
            $"data: {System.Text.Json.JsonSerializer.Serialize(payload, EventJsonOptions)}\n\n", ct);
        await Response.Body.FlushAsync(ct);
    }

    private static SourceDocumentDto ToSourceDto(SearchResult result) => new(
        DocumentId: result.DocumentId,
        DocumentName: result.DocumentName,
        ChunkIndex: result.ChunkIndex,
        PageNumber: result.PageNumber,
        Score: result.Score,
        TextPreview: result.Text.Length > 200 ? result.Text[..200] + "..." : result.Text,
        BlockKind: result.BlockKind,
        Section: result.Section);

    private static readonly System.Text.Json.JsonSerializerOptions EventJsonOptions = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
    };
}

public class SearchRequest
{
    public string Query { get; set; } = string.Empty;
    public int TopK { get; set; } = 5;
}
