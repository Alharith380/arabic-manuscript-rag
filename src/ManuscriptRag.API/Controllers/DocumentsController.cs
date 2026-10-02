using ManuscriptRag.API.Models.Requests;
using ManuscriptRag.Application.UseCases.Chat.SendMessage;
using ManuscriptRag.Application.UseCases.Documents.DeleteDocument;
using ManuscriptRag.Application.UseCases.Documents.GetDocuments;
using ManuscriptRag.Application.UseCases.Documents.ProcessImage;
using ManuscriptRag.Domain.Interfaces.Repositories;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ManuscriptRag.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DocumentsController : ControllerBase
{
    private readonly long _maxImageSize = 20 * 1024 * 1024;

    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/tiff",
        "image/bmp", "application/pdf"
    };

    [HttpPost("process")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ProcessImage(
        [FromForm] ProcessImageRequest request,
        [FromServices] ISender sender,
        CancellationToken ct)
    {
        if (request.Image is null || request.Image.Length == 0)
            return BadRequest(new { error = "No image file provided." });

        if (request.Image.Length > _maxImageSize)
            return BadRequest(new { error = $"File size exceeds limit of {_maxImageSize / (1024 * 1024)}MB." });

        if (!AllowedMimeTypes.Contains(request.Image.ContentType ?? string.Empty))
            return BadRequest(new { error = "Unsupported image type. Allowed: jpeg, png, webp, tiff, bmp, pdf." });

        using var memoryStream = new MemoryStream();
        await request.Image.CopyToAsync(memoryStream, ct);
        var bytes = memoryStream.ToArray();

        var command = new ProcessImageCommand(
            request.Image.FileName,
            request.Image.ContentType ?? string.Empty,
            bytes);

        var result = await sender.Send(command, ct);

        return Ok(new
        {
            documentId = result.DocumentId,
            status = result.Status.ToString(),
            extractedText = result.ExtractedText,
            chunkCount = result.ChunkCount
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromServices] ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(new GetDocumentsQuery(), ct);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        [FromServices] IDocumentRepository repo,
        CancellationToken ct)
    {
        var doc = await repo.GetByIdAsync(id, ct);
        if (doc is null)
            return NotFound(new { error = $"Document '{id}' not found." });

        return Ok(new
        {
            doc.Id,
            doc.FileName,
            status = doc.Status.ToString(),
            doc.FailureReason,
            doc.ExtractedText,
            doc.CreatedAt,
            doc.ProcessedAt,
            chunkCount = doc.Chunks.Count
        });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromServices] ISender sender,
        CancellationToken ct)
    {
        await sender.Send(new DeleteDocumentCommand(id), ct);
        return NoContent();
    }
}
