using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ManuscriptRag.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SettingsController : ControllerBase
{
    [HttpPost("api-key")]
    public IActionResult SetApiKey(
        [FromBody] SetApiKeyRequest request,
        [FromServices] IApiKeyProvider apiKeyProvider)
    {
        if (string.IsNullOrWhiteSpace(request.ApiKey))
            return BadRequest(new { error = "API key cannot be empty." });

        var success = apiKeyProvider.SetApiKey(request.ApiKey.Trim());
        if (!success)
            return BadRequest(new { error = "Failed to store API key." });

        return Ok(new { message = "API key configured successfully." });
    }

    [HttpGet("api-key")]
    public IActionResult GetApiKeyStatus([FromServices] IApiKeyProvider apiKeyProvider)
    {
        return Ok(new { configured = apiKeyProvider.IsConfigured() });
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(
        [FromServices] IDocumentRepository documentRepo,
        [FromServices] IChunkRepository chunkRepo,
        [FromServices] ITranscriptRepository transcriptRepo,
        [FromServices] IVectorStoreService vectorStore,
        CancellationToken ct)
    {
        var documents = await documentRepo.GetAllAsync(ct);
        var chunks = await chunkRepo.GetAllAsync(ct);
        var transcripts = await transcriptRepo.GetAllAsync(ct);
        var vectorCount = await vectorStore.GetCountAsync(ct);

        return Ok(new
        {
            totalDocuments = documents.Count,
            processedDocuments = documents.Count(d => d.Status == Domain.Enums.DocumentStatus.Completed),
            failedDocuments = documents.Count(d => d.Status == Domain.Enums.DocumentStatus.Failed),
            pendingDocuments = documents.Count(d => d.Status == Domain.Enums.DocumentStatus.Pending),
            totalChunks = chunks.Count,
            totalTranscripts = transcripts.Count,
            vectorStoreCount = vectorCount
        });
    }
}

public class SetApiKeyRequest
{
    public string ApiKey { get; set; } = string.Empty;
}
