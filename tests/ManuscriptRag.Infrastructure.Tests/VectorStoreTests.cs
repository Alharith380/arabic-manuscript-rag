using FluentAssertions;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Infrastructure.Persistence;
using ManuscriptRag.Infrastructure.VectorStore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Qdrant.Client;
using Xunit;

namespace ManuscriptRag.Infrastructure.Tests;

/// <summary>
/// Registration and failure behaviour of the vector store adapters: the provider switch is what
/// makes "InMemory in development, Qdrant in production" true, so it is pinned down by tests.
/// </summary>
public class VectorStoreTests
{
    private static IConfiguration Configuration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build();

    private static ServiceProvider BuildProvider(params (string Key, string Value)[] settings)
    {
        var configuration = Configuration(settings);

        var services = new ServiceCollection();

        // The API host registers these two; a bare ServiceCollection has to do it explicitly.
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public void WithTheInMemoryProvider_RegistersTheInMemoryStore()
    {
        using var provider = BuildProvider(("VectorStore:Provider", "InMemory"));

        provider.GetRequiredService<IVectorStoreService>().Should().BeOfType<InMemoryVectorStore>();
    }

    [Fact]
    public void WithNoProviderConfigured_FallsBackToTheInMemoryStore()
    {
        using var provider = BuildProvider(("Database:ConnectionString", "Data Source=:memory:"));

        provider.GetRequiredService<IVectorStoreService>().Should().BeOfType<InMemoryVectorStore>();
    }

    [Fact]
    public void WithTheQdrantProvider_RegistersTheQdrantStore()
    {
        using var provider = BuildProvider(
            ("VectorStore:Provider", "Qdrant"),
            ("VectorStore:QdrantUrl", "http://localhost:6333"),
            ("VectorStore:CollectionName", "test_chunks"),
            ("VectorStore:VectorDimensions", "1024"),
            ("Database:ConnectionString", "Data Source=:memory:"));

        var store = provider.GetRequiredService<IVectorStoreService>();

        store.Should().BeOfType<QdrantVectorStore>();
        store.Should().BeSameAs(
            provider.GetRequiredService<QdrantVectorStore>(),
            "the pipeline and the health/stats endpoints must see the same collection");
    }

    [Fact]
    public void AddInfrastructure_RegistersEveryAdapterTheApplicationNeeds()
    {
        using var provider = BuildProvider(("VectorStore:Provider", "InMemory"));
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;

        services.GetService<IDocumentRepository>().Should().NotBeNull();
        services.GetService<IChunkRepository>().Should().NotBeNull();
        services.GetService<ITranscriptRepository>().Should().NotBeNull();
        services.GetService<IApiKeyProvider>().Should().NotBeNull();
        services.GetService<IFileStorage>().Should().NotBeNull();
        services.GetService<IImagePreprocessor>().Should().NotBeNull();
        services.GetService<IOcrService>().Should().NotBeNull();
        services.GetService<IEmbeddingService>().Should().NotBeNull();
        services.GetService<IChatService>().Should().NotBeNull();
        services.GetService<IAudioTranscriptionService>().Should().NotBeNull();
        services.GetService<IVectorStoreService>().Should().NotBeNull();
        services.GetService<AppDbContext>().Should().NotBeNull();
    }

    [Fact]
    public async Task QdrantStore_WhenTheServerIsUnreachable_DegradesInsteadOfThrowing()
    {
        var store = new QdrantVectorStore(
            new QdrantClient(new Uri("http://127.0.0.1:1")),
            Configuration(
                ("VectorStore:CollectionName", "unreachable_chunks"),
                ("VectorStore:VectorDimensions", "3")),
            NullLogger<QdrantVectorStore>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        (await store.IsHealthyAsync(cts.Token)).Should().BeFalse();
        (await store.GetCountAsync(cts.Token)).Should().Be(0);
        (await store.SearchAsync(new[] { 1f, 0f, 0f }, 5, cts.Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task QdrantStore_AgainstALiveServer_UpsertsSearchesAndDeletes()
    {
        var url = Environment.GetEnvironmentVariable("QDRANT_URL");

        if (string.IsNullOrWhiteSpace(url))
            return; // Opt-in: start Qdrant (docker compose up -d qdrant) and set QDRANT_URL.

        var collection = $"manuscript_chunks_test_{Guid.NewGuid():N}";

        var store = new QdrantVectorStore(
            new QdrantClient(new Uri(url)),
            Configuration(
                ("VectorStore:CollectionName", collection),
                ("VectorStore:VectorDimensions", "3")),
            NullLogger<QdrantVectorStore>.Instance);

        var documentId = Guid.NewGuid();
        var chunkId = Guid.NewGuid();

        await store.UpsertAsync(chunkId, new[] { 1f, 0f, 0f }, new Dictionary<string, string>
        {
            ["documentId"] = documentId.ToString(),
            ["documentName"] = "live.pdf",
            ["text"] = "الماء الطهور هو الباقي على أصل خلافته.",
            ["chunkIndex"] = "2",
            ["pageNumber"] = "7",
            ["startChar"] = "10",
            ["endChar"] = "22",
            ["blockKind"] = "Table",
            ["section"] = "باب المياه",
            ["blockIndex"] = "0"
        });

        (await store.IsHealthyAsync()).Should().BeTrue("the collection must be created on first use");
        (await store.GetCountAsync()).Should().Be(1);

        var results = await store.SearchAsync(new[] { 1f, 0f, 0f }, 5);

        results.Should().ContainSingle();
        results[0].ChunkId.Should().Be(chunkId);
        results[0].DocumentId.Should().Be(documentId);
        results[0].DocumentName.Should().Be("live.pdf");
        results[0].Text.Should().Be("الماء الطهور هو الباقي على أصل خلافته.");
        results[0].ChunkIndex.Should().Be(2);
        results[0].PageNumber.Should().Be(7);
        results[0].StartChar.Should().Be(10);
        results[0].EndChar.Should().Be(22);
        results[0].BlockKind.Should().Be("Table");
        results[0].Section.Should().Be("باب المياه");
        results[0].Score.Should().BeGreaterThan(0.99f);

        await store.DeleteByDocumentAsync(documentId);
        (await store.GetCountAsync()).Should().Be(0);
    }
}
