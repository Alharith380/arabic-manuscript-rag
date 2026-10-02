using System.Globalization;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace ManuscriptRag.Infrastructure.VectorStore;

public class QdrantVectorStore : IVectorStoreService
{
    private readonly QdrantClient _client;
    private readonly string _collectionName;
    private readonly int _vectorDimensions;
    private readonly ILogger<QdrantVectorStore> _logger;

    /// <summary>Guards the one-time collection bootstrap against concurrent first calls.</summary>
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _collectionReady;

    public QdrantVectorStore(
        QdrantClient client,
        IConfiguration configuration,
        ILogger<QdrantVectorStore> logger)
    {
        _client = client;
        _logger = logger;
        _collectionName = configuration.GetValue<string>("VectorStore:CollectionName")
            ?? "manuscript_chunks";
        _vectorDimensions = configuration.GetValue<int>("VectorStore:VectorDimensions", 1024);
    }

    public async Task UpsertAsync(
        Guid chunkId,
        float[] embedding,
        IReadOnlyDictionary<string, string> metadata,
        CancellationToken ct = default)
    {
        try
        {
            await EnsureCollectionAsync(ct);

            var point = new PointStruct
            {
                Id = chunkId,
                Vectors = embedding,
            };

            foreach (var kvp in metadata)
            {
                point.Payload.Add(kvp.Key, kvp.Value);
            }

            await _client.UpsertAsync(
                _collectionName,
                new[] { point },
                cancellationToken: ct);

            _logger.LogDebug("Upserted vector point {ChunkId}", chunkId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to upsert vector point {ChunkId}", chunkId);
            throw;
        }
    }

    public async Task<List<SearchResult>> SearchAsync(
        float[] queryEmbedding,
        int topK = 5,
        CancellationToken ct = default)
    {
        try
        {
            await EnsureCollectionAsync(ct);

            var results = await _client.SearchAsync(
                _collectionName,
                queryEmbedding,
                limit: (ulong)topK,
                cancellationToken: ct);

            var searchResults = new List<SearchResult>();

            foreach (var scored in results)
            {
                var payload = scored.Payload;

                searchResults.Add(new SearchResult
                {
                    ChunkId = AsGuid(scored.Id),
                    DocumentId = AsGuid(payload.GetValueOrDefault("documentId")),
                    DocumentName = AsText(payload.GetValueOrDefault("documentName")) ?? string.Empty,
                    Text = AsText(payload.GetValueOrDefault("text")) ?? string.Empty,
                    ChunkIndex = AsInt(payload.GetValueOrDefault("chunkIndex")),
                    PageNumber = AsPage(payload.GetValueOrDefault("pageNumber")),
                    StartChar = AsInt(payload.GetValueOrDefault("startChar")),
                    EndChar = AsInt(payload.GetValueOrDefault("endChar")),
                    BlockKind = AsText(payload.GetValueOrDefault("blockKind")) ?? string.Empty,
                    Section = AsText(payload.GetValueOrDefault("section")) is { Length: > 0 } section
                        ? section
                        : null,
                    Score = scored.Score
                });
            }

            _logger.LogDebug("Search returned {Count} results", searchResults.Count);
            return searchResults;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to search vectors");
            return new List<SearchResult>();
        }
    }

    public async Task DeleteByDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        try
        {
            var filter = new Filter
            {
                Must =
                {
                    new Condition
                    {
                        Field = new FieldCondition
                        {
                            Key = "documentId",
                            Match = new Match
                            {
                                Keyword = documentId.ToString()
                            }
                        }
                    }
                }
            };

            await _client.DeleteAsync(
                _collectionName,
                filter,
                cancellationToken: ct);

            _logger.LogDebug("Deleted vectors for document {DocumentId}", documentId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete vectors for document {DocumentId}", documentId);
        }
    }

    public async Task<int> GetCountAsync(CancellationToken ct = default)
    {
        try
        {
            await EnsureCollectionAsync(ct);

            var info = await _client.GetCollectionInfoAsync(
                _collectionName,
                cancellationToken: ct);

            return (int)info.PointsCount;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get vector count for collection {Collection}", _collectionName);
            return 0;
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            await EnsureCollectionAsync(ct);

            await _client.GetCollectionInfoAsync(
                _collectionName,
                cancellationToken: ct);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Qdrant health check failed for collection {Collection}", _collectionName);
            return false;
        }
    }

    /// <summary>
    /// Reads a payload value as text.
    ///
    /// A payload is a tagged union, so a string written by the pipeline has to be read through
    /// <c>StringValue</c>: <c>ToString()</c> returns the protobuf debug representation
    /// (<c>string_value: "..."</c>), which would make every parsed id and number fail.
    /// </summary>
    private static string? AsText(Value? value) => value?.KindCase switch
    {
        Value.KindOneofCase.StringValue => value.StringValue,
        Value.KindOneofCase.IntegerValue => value.IntegerValue.ToString(CultureInfo.InvariantCulture),
        Value.KindOneofCase.DoubleValue => value.DoubleValue.ToString(CultureInfo.InvariantCulture),
        Value.KindOneofCase.BoolValue => value.BoolValue.ToString(),
        _ => null
    };

    private static int AsInt(Value? value) =>
        int.TryParse(AsText(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : 0;

    private static int? AsPage(Value? value) =>
        int.TryParse(AsText(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    private static Guid AsGuid(Value? value) =>
        Guid.TryParse(AsText(value), out var id) ? id : Guid.Empty;

    /// <summary>Point ids are either a UUID string or a number; the pipeline only writes UUIDs.</summary>
    private static Guid AsGuid(PointId pointId) =>
        Guid.TryParse(pointId.Uuid, out var parsed) ? parsed : Guid.Empty;

    /// <summary>
    /// Creates the collection on first use, so a fresh Qdrant instance works without manual setup.
    /// The vector size must match the embedding model (1024 for <c>mistral-embed</c>).
    /// </summary>
    private async Task EnsureCollectionAsync(CancellationToken ct)
    {
        if (_collectionReady)
            return;

        await _initLock.WaitAsync(ct);
        try
        {
            if (_collectionReady)
                return;

            if (!await _client.CollectionExistsAsync(_collectionName, ct))
            {
                await _client.CreateCollectionAsync(
                    _collectionName,
                    new VectorParams
                    {
                        Size = (ulong)_vectorDimensions,
                        Distance = Distance.Cosine
                    },
                    cancellationToken: ct);

                _logger.LogInformation(
                    "Created Qdrant collection {Collection} with {Dimensions} dimensions",
                    _collectionName, _vectorDimensions);
            }

            _collectionReady = true;
        }
        finally
        {
            _initLock.Release();
        }
    }
}
