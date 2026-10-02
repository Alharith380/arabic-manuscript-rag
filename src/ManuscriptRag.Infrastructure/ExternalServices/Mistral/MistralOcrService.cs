using System.Text.Json;
using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;
using OcrPageDomain = ManuscriptRag.Domain.Interfaces.Services.OcrPage;

namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral;

public class MistralOcrService : IOcrService
{
    private readonly MistralApiClient _client;
    private readonly string _model;

    public MistralOcrService(MistralApiClient client, string model = "mistral-ocr-latest")
    {
        _client = client;
        _model = model;
    }

    public async Task<OcrResult> ExtractTextAsync(
        string imageBase64,
        string mimeType,
        CancellationToken ct = default)
    {
        var request = new OcrRequest
        {
            Model = _model,
            Document = new OcrDocument
            {
                Type = "image_url",
                ImageUrl = $"data:{mimeType};base64,{imageBase64}"
            }
        };

        var response = await _client.PostAsync<OcrResponse>("/v1/ocr", request, ct);

        var pages = response.Pages.Select((p, i) => new OcrPageDomain
        {
            PageNumber = p.Index,
            Markdown = p.Markdown
        }).ToList();

        var fullText = string.Join("\n\n", pages.Select(p => p.Markdown));

        return new OcrResult
        {
            Text = fullText,
            PageCount = pages.Count,
            Pages = pages
        };
    }
}
