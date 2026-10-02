namespace ManuscriptRag.Application.Configuration;

public class RagOptions
{
    public const string SectionName = "Rag";
    public int TopK { get; set; } = 5;
    public double MinimumScore { get; set; } = 0.0;
    public int MaxHistoryMessages { get; set; } = 20;
    public int MaxMessageLength { get; set; } = 4000;
}

public class ChunkingOptions
{
    public const string SectionName = "Chunking";
    public int ChunkSize { get; set; } = 500;
    public int Overlap { get; set; } = 50;
    public int MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024;
    public int MaxImageSizeBytes { get; set; } = 20 * 1024 * 1024;
}

public class MistralOptions
{
    public const string SectionName = "Mistral";
    public string BaseUrl { get; set; } = "https://api.mistral.ai";
    public string? ApiKey { get; set; }
    public string OcrModel { get; set; } = "mistral-ocr-latest";
    public string EmbeddingModel { get; set; } = "mistral-embed";
    public string ChatModel { get; set; } = "mistral-small-latest";
    public int TimeoutSeconds { get; set; } = 120;
    public int MaxRetries { get; set; } = 3;
    public int BatchSize { get; set; } = 32;
}
