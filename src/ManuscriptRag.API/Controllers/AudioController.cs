using ManuscriptRag.API.Models.Requests;
using ManuscriptRag.Application.UseCases.Audio.TranscribeAudio;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ManuscriptRag.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AudioController : ControllerBase
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/mpeg", "audio/wav", "audio/ogg", "audio/webm", "audio/m4a",
        "audio/x-m4a", "audio/mp4", "audio/flac", "audio/aac",
        "video/mp4", "video/webm", "video/ogg"
    };

    private readonly long _maxFileSize = 100 * 1024 * 1024;

    [HttpPost("transcribe")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Transcribe(
        [FromForm] TranscribeAudioRequest request,
        [FromServices] ISender sender,
        CancellationToken ct)
    {
        if (request.Audio is null || request.Audio.Length == 0)
            return BadRequest(new { error = "No audio file provided." });

        if (request.Audio.Length > _maxFileSize)
            return BadRequest(new { error = $"File size exceeds limit of {_maxFileSize / (1024 * 1024)}MB." });

        var contentType = request.Audio.ContentType ?? string.Empty;
        if (!AllowedMimeTypes.Contains(contentType))
            return BadRequest(new { error = "Unsupported audio type. Allowed: mp3, wav, ogg, webm, m4a, mp4, flac, aac." });

        using var stream = new MemoryStream();
        await request.Audio.CopyToAsync(stream, ct);
        stream.Position = 0;

        var command = new TranscribeAudioCommand(
            request.Audio.FileName,
            contentType,
            stream,
            request.SearchAfterTranscription,
            request.TopK);

        var result = await sender.Send(command, ct);

        return Ok(new
        {
            transcribedText = result.TranscribedText,
            language = result.Language,
            searchResults = result.SearchResults
        });
    }
}
