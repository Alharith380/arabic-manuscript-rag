using System.Net.Http.Headers;
using ManuscriptRag.Application;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Infrastructure.ExternalServices.Mistral;
using ManuscriptRag.Infrastructure.ExternalServices.Whisper;
using ManuscriptRag.Infrastructure.Imaging;
using ManuscriptRag.Infrastructure.Persistence;
using ManuscriptRag.Infrastructure.Persistence.Repositories;
using ManuscriptRag.Infrastructure.Storage;
using ManuscriptRag.Infrastructure.VectorStore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Qdrant.Client;

namespace ManuscriptRag.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Options
        services.Configure<MistralOptions>(configuration.GetSection(MistralOptions.SectionName));
        services.Configure<ChunkingOptions>(configuration.GetSection(ChunkingOptions.SectionName));
        services.Configure<RagOptions>(configuration.GetSection(RagOptions.SectionName));
        services.Configure<ImagePreprocessingOptions>(
            configuration.GetSection(ImagePreprocessingOptions.SectionName));

        // Image pre-processing: orientation, borders/frame, deskew, spread split, contrast
        services.AddSingleton<IImagePreprocessor>(sp =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ImagePreprocessingOptions>>();
            var logger = sp.GetRequiredService<ILogger<ImageSharpPreprocessor>>();
            return new ImageSharpPreprocessor(options.Value, logger);
        });

        // SQLite
        var connectionString = configuration.GetValue<string>("Database:ConnectionString")
            ?? "Data Source=manuscripts.db";

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IChunkRepository, ChunkRepository>();
        services.AddScoped<ITranscriptRepository, TranscriptRepository>();

        // API Key Provider
        services.AddSingleton<IApiKeyProvider, ApiKeyProvider>();

        // File Storage
        services.AddSingleton<IFileStorage>(sp =>
        {
            var basePath = configuration.GetValue<string>("FileStorage:BasePath") ?? "uploads";
            return new LocalFileStorage(basePath);
        });

        // Vector Store: InMemory for development, Qdrant for production
        var vectorProvider = configuration.GetValue<string>("VectorStore:Provider") ?? "InMemory";
        if (vectorProvider.Equals("Qdrant", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton(sp =>
            {
                var url = configuration.GetValue<string>("VectorStore:QdrantUrl") ?? "http://localhost:6333";
                var apiKey = configuration.GetValue<string>("VectorStore:QdrantApiKey");
                var logger = sp.GetRequiredService<ILogger<QdrantVectorStore>>();

                var client = string.IsNullOrWhiteSpace(apiKey)
                    ? new QdrantClient(new Uri(url))
                    : new QdrantClient(new Uri(url), apiKey: apiKey);

                return new QdrantVectorStore(client, configuration, logger);
            });

            // One instance must serve both IVectorStoreService and the concrete type used by health checks.
            services.AddSingleton<IVectorStoreService>(sp => sp.GetRequiredService<QdrantVectorStore>());
        }
        else
        {
            services.AddSingleton<IVectorStoreService, InMemoryVectorStore>();
        }

        // Mistral HTTP Client
        services.AddHttpClient<MistralApiClient>(client =>
        {
            var baseUrl = configuration.GetValue<string>("Mistral:BaseUrl") ?? "https://api.mistral.ai";
            client.BaseAddress = new Uri(baseUrl);
            client.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
            client.Timeout = TimeSpan.FromSeconds(
                configuration.GetValue<int>("Mistral:TimeoutSeconds", 120));
        });

        // Mistral Services
        services.AddScoped<IOcrService>(sp =>
        {
            var client = sp.GetRequiredService<MistralApiClient>();
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MistralOptions>>();
            return new MistralOcrService(client, options.Value.OcrModel);
        });

        services.AddScoped<IEmbeddingService>(sp =>
        {
            var client = sp.GetRequiredService<MistralApiClient>();
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MistralOptions>>();
            var logger = sp.GetRequiredService<ILogger<MistralEmbeddingService>>();
            return new MistralEmbeddingService(client, options, logger);
        });

        services.AddScoped<IChatService>(sp =>
        {
            var client = sp.GetRequiredService<MistralApiClient>();
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MistralOptions>>();
            return new MistralChatService(client, options.Value.ChatModel);
        });

        // Mistral API Client
        services.AddScoped<MistralApiClient>(sp =>
        {
            var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
            var httpClient = httpClientFactory.CreateClient(nameof(MistralApiClient));
            var apiKeyProvider = sp.GetRequiredService<IApiKeyProvider>();
            var logger = sp.GetRequiredService<ILogger<MistralApiClient>>();

            return new MistralApiClient(httpClient, () => apiKeyProvider.GetApiKey(), logger);
        });

        // Whisper API
        services.Configure<WhisperApiOptions>(configuration.GetSection(WhisperApiOptions.SectionName));
        services.AddHttpClient<IAudioTranscriptionService, WhisperTranscriptionService>(client =>
        {
            var baseUrl = configuration.GetValue<string>("WhisperApi:BaseUrl") ?? "http://localhost:8000";
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(
                configuration.GetValue<int>("WhisperApi:TimeoutSeconds", 300));
        });

        return services;
    }

    public static IServiceCollection AddInfrastructureMigrations(this IServiceCollection services)
    {
        using var scope = services.BuildServiceProvider().CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Database.EnsureCreated();
        return services;
    }
}
