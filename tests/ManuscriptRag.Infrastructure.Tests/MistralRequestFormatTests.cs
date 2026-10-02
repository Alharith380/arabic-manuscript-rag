using System.Text.Json;
using FluentAssertions;
using ManuscriptRag.Infrastructure.ExternalServices.Mistral;
using ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

/// <summary>
/// Wire format of the provider requests. These are the exact shapes the Mistral endpoints accept:
/// the SDKs rename some fields (they send <c>inputs</c> and the REST API wants <c>input</c>), so
/// every request model is pinned against the shared serializer options here.
/// </summary>
public class MistralRequestFormatTests
{
    private static string Serialize(object request) =>
        JsonSerializer.Serialize(request, MistralApiClient.JsonOptions);

    [Fact]
    public void EmbeddingRequest_UsesTheSingularInputField()
    {
        var json = Serialize(new EmbeddingRequest
        {
            Model = "mistral-embed",
            Inputs = new List<string> { "first text", "second text" }
        });

        json.Should().Contain("\"input\":[\"first text\",\"second text\"]");
        json.Should().NotContain("inputs", "the REST API rejects the SDK field name");
        json.Should().Contain("\"model\":\"mistral-embed\"");
    }

    [Fact]
    public void OcrRequest_UsesTheDocumentImageUrlShape()
    {
        var json = Serialize(new OcrRequest
        {
            Model = "mistral-ocr-latest",
            Document = new OcrDocument
            {
                Type = "image_url",
                ImageUrl = "data:image/png;base64,AAAA"
            }
        });

        json.Should().Contain("\"model\":\"mistral-ocr-latest\"");
        json.Should().Contain("\"document\":{");
        json.Should().Contain("\"type\":\"image_url\"");
        json.Should().Contain("\"image_url\":\"data:image/png;base64,AAAA\"");
    }

    [Fact]
    public void ChatRequest_UsesTheSnakeCaseFieldsTheApiExpects()
    {
        var json = Serialize(new ChatRequest
        {
            Model = "mistral-small-latest",
            Messages = new List<ChatMessage> { new() { Role = "user", Content = "hello" } },
            Stream = false
        });

        json.Should().Contain("\"model\":\"mistral-small-latest\"");
        json.Should().Contain("\"messages\":[");
        json.Should().Contain("\"role\":\"user\"");
        json.Should().Contain("\"max_tokens\":");
        json.Should().Contain("\"stream\":false");
    }
}
