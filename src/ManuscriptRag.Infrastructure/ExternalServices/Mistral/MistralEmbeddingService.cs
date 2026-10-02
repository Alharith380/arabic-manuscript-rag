using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Infrastructure.ExternalServices.Mistral.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ManuscriptRag.Application.Configuration;

namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral;

public class MistralEmbeddingService : IEmbeddingService
{
    private readonly MistralApiClient _client;
    private readonly string _model;
    private readonly int _batchSize;
    private readonly ILogger<MistralEmbeddingService> _logger;

    public MistralEmbeddingService(
        MistralApiClient client,
        IOptions<MistralOptions> options,
        ILogger<MistralEmbeddingService> logger)
    {
        _client = client;
        _model = options.Value.EmbeddingModel;
        _batchSize = options.Value.BatchSize > 0 ? options.Value.BatchSize : 32;
        _logger = logger;
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct = default)
    {
        var request = new EmbeddingRequest
        {
            Model = _model,
            Inputs = new List<string> { text }
        };

        var response = await _client.PostAsync<EmbeddingResponse>("/v1/embeddings", request, ct);
        return response.Data[0].Embedding.ToArray();
    }

    public async Task<List<float[]>> GenerateEmbeddingsBatchAsync(
        List<string> texts,
        CancellationToken ct = default)
    {
        if (texts.Count <= _batchSize)
        {
            return await GenerateBatchAsync(texts, ct);
        }

        _logger.LogInformation(
            "Splitting {TotalTexts} texts into batches of {BatchSize}",
            texts.Count, _batchSize);

        var allEmbeddings = new List<float[]>(texts.Count);
        var batches = texts
            .Select((text, index) => new { text, index })
            .GroupBy(x => x.index / _batchSize)
            .Select(g => g.Select(x => (x.index, x.text)).ToList())
            .ToList();

        foreach (var batch in batches)
        {
            var batchTexts = batch.Select(x => x.text).ToList();
            var batchResults = await GenerateBatchAsync(batchTexts, ct);

            for (int i = 0; i < batch.Count; i++)
            {
                allEmbeddings.Add(batchResults[i]);
            }

            _logger.LogDebug(
                "Completed batch {BatchNumber}/{TotalBatches} ({Count} embeddings)",
                batches.IndexOf(batch) + 1, batches.Count, batch.Count);
        }

        return allEmbeddings;
    }

    private async Task<List<float[]>> GenerateBatchAsync(
        List<string> texts, CancellationToken ct)
    {
        var request = new EmbeddingRequest
        {
            Model = _model,
            Inputs = texts
        };

        var response = await _client.PostAsync<EmbeddingResponse>("/v1/embeddings", request, ct);
        return response.Data
            .OrderBy(d => d.Index)
            .Select(d => d.Embedding.ToArray())
            .ToList();
    }
}
