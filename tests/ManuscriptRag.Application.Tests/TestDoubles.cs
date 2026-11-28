using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Application.Tests;

/// <summary>
/// Hand written test doubles for the ports the use cases depend on. They keep the tests free of
/// mocking frameworks: every double records what the handler asked it to do, so a test can assert
/// on the calls as well as on the result.
/// </summary>
internal class FakeDocumentRepository : IDocumentRepository
{
    private readonly Dictionary<Guid, Document> _documents = new();

    public int SaveCount { get; private set; }

    public Task<Document?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_documents.TryGetValue(id, out var document) ? document : null);

    public Task<Document?> GetByContentHashAsync(string contentHash, CancellationToken ct = default) =>
        Task.FromResult(_documents.Values.FirstOrDefault(d => d.ContentHash == contentHash));

    public Task<IReadOnlyList<Document>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Document>>(_documents.Values.ToList());

    public Task SaveAsync(Document document, CancellationToken ct = default)
    {
        _documents[document.Id] = document;
        SaveCount++;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        _documents.Remove(id);
        return Task.CompletedTask;
    }
}

internal class FakeChunkRepository : IChunkRepository
{
    private readonly List<DocumentChunk> _chunks = new();

    public IReadOnlyList<DocumentChunk> Saved => _chunks;
    public int SaveRangeCount { get; private set; }

    public Task<List<DocumentChunk>> GetByDocumentIdAsync(Guid documentId, CancellationToken ct = default) =>
        Task.FromResult(_chunks.Where(c => c.DocumentId == documentId).OrderBy(c => c.ChunkIndex).ToList());

    public Task<List<DocumentChunk>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult(_chunks.ToList());

    public Task SaveRangeAsync(List<DocumentChunk> chunks, CancellationToken ct = default)
    {
        _chunks.AddRange(chunks);
        SaveRangeCount++;
        return Task.CompletedTask;
    }

    public Task DeleteByDocumentIdAsync(Guid documentId, CancellationToken ct = default)
    {
        _chunks.RemoveAll(c => c.DocumentId == documentId);
        return Task.CompletedTask;
    }
}

internal class FakeTranscriptRepository : ITranscriptRepository
{
    private readonly List<Transcript> _transcripts = new();

    public IReadOnlyList<Transcript> Saved => _transcripts;

    public Task<IReadOnlyList<Transcript>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Transcript>>(_transcripts.ToList());

    public Task SaveAsync(Transcript transcript, CancellationToken ct = default)
    {
        _transcripts.Add(transcript);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        _transcripts.RemoveAll(t => t.Id == id);
        return Task.CompletedTask;
    }
}

internal class FakeFileStorage : IFileStorage
{
    private readonly Dictionary<string, byte[]> _files = new();

    public IReadOnlyDictionary<string, byte[]> Files => _files;

    public Task<string> SaveAsync(byte[] content, string originalFileName, string contentType, CancellationToken ct = default)
    {
        var key = $"stored/{Guid.NewGuid():N}_{originalFileName}";
        _files[key] = content;
        return Task.FromResult(key);
    }

    public Task<byte[]> GetAsync(string storageReference, CancellationToken ct = default) =>
        Task.FromResult(_files.TryGetValue(storageReference, out var content) ? content : Array.Empty<byte>());

    public Task DeleteAsync(string storageReference, CancellationToken ct = default)
    {
        _files.Remove(storageReference);
        return Task.CompletedTask;
    }
}

/// <summary>Pre-processor double: returns one logical page per configured page text.</summary>
internal class FakeImagePreprocessor : IImagePreprocessor
{
    private readonly IReadOnlyList<string> _pageTexts;

    public FakeImagePreprocessor(params string[] pageTexts) => _pageTexts = pageTexts;

    public string LastMimeType { get; private set; } = string.Empty;
    public byte[] LastContent { get; private set; } = Array.Empty<byte>();

    public Task<PreprocessedDocument> ProcessAsync(byte[] content, string mimeType, CancellationToken ct = default)
    {
        LastContent = content;
        LastMimeType = mimeType;

        return Task.FromResult(new PreprocessedDocument
        {
            WasPreprocessed = true,
            Notes = new[] { $"pages: {_pageTexts.Count}" },
            Pages = _pageTexts
                .Select((_, index) => new PreprocessedPage
                {
                    PageNumber = index + 1,
                    Content = System.Text.Encoding.UTF8.GetBytes($"page-{index + 1}"),
                    MimeType = "image/jpeg"
                })
                .ToList()
        });
    }
}

/// <summary>
/// OCR double: answers with the next configured markdown page per call and can be made to fail.
/// It returns the markdown in <see cref="OcrResult.Text"/> (no page list), which is what the
/// pipeline must handle for providers that do not report per page output.
/// </summary>
internal class FakeOcrService : IOcrService
{
    private readonly Queue<string> _pageMarkdown;

    public FakeOcrService(params string[] pageMarkdown) => _pageMarkdown = new Queue<string>(pageMarkdown);

    public Exception? Failure { get; set; }
    public int Calls { get; private set; }

    public Task<OcrResult> ExtractTextAsync(string imageBase64, string mimeType, CancellationToken ct = default)
    {
        Calls++;

        if (Failure is not null)
            throw Failure;

        var markdown = _pageMarkdown.Count > 0 ? _pageMarkdown.Dequeue() : string.Empty;
        return Task.FromResult(new OcrResult { Text = markdown, PageCount = 1 });
    }
}

internal class FakeEmbeddingService : IEmbeddingService
{
    public Exception? Failure { get; set; }
    public int SingleCalls { get; private set; }
    public int BatchCalls { get; private set; }
    public List<string> EmbeddedTexts { get; } = new();
    public List<List<string>> Batches { get; } = new();

    public Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct = default)
    {
        SingleCalls++;
        EmbeddedTexts.Add(text);

        return Failure is not null
            ? Task.FromException<float[]>(Failure)
            : Task.FromResult(Vector(text));
    }

    public Task<List<float[]>> GenerateEmbeddingsBatchAsync(List<string> texts, CancellationToken ct = default)
    {
        BatchCalls++;
        Batches.Add(texts);
        EmbeddedTexts.AddRange(texts);

        return Failure is not null
            ? Task.FromException<List<float[]>>(Failure)
            : Task.FromResult(texts.Select(Vector).ToList());
    }

    /// <summary>A stable vector per text, so ranking and metadata checks stay reproducible.</summary>
    private static float[] Vector(string text) =>
        new[] { 1f, text.Length, text.GetHashCode(StringComparison.Ordinal) % 97 / 97f };
}

/// <summary>Vector store double: keeps upserts and answers searches the test queued.</summary>
internal class FakeVectorStore : IVectorStoreService
{
    private readonly Dictionary<Guid, Dictionary<string, string>> _points = new();

    public IReadOnlyDictionary<Guid, Dictionary<string, string>> Points => _points;
    public List<SearchResult> SearchResults { get; } = new();
    public int SearchCalls { get; private set; }
    public int DeleteCalls { get; private set; }
    public int LastTopK { get; private set; }

    public Task UpsertAsync(
        Guid chunkId,
        float[] embedding,
        IReadOnlyDictionary<string, string> metadata,
        CancellationToken ct = default)
    {
        _points[chunkId] = new Dictionary<string, string>(metadata);
        return Task.CompletedTask;
    }

    public Task<List<SearchResult>> SearchAsync(float[] queryEmbedding, int topK = 5, CancellationToken ct = default)
    {
        SearchCalls++;
        LastTopK = topK;
        return Task.FromResult(SearchResults.Take(topK).ToList());
    }

    public Task DeleteByDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        DeleteCalls++;

        foreach (var point in _points
                     .Where(p => p.Value.GetValueOrDefault("documentId") == documentId.ToString())
                     .ToList())
        {
            _points.Remove(point.Key);
        }

        return Task.CompletedTask;
    }

    public Task<int> GetCountAsync(CancellationToken ct = default) => Task.FromResult(_points.Count);

    public Task<bool> IsHealthyAsync(CancellationToken ct = default) => Task.FromResult(true);
}

/// <summary>Chat double: records the prompt, history and question it received.</summary>
internal class FakeChatService : IChatService
{
    public string Answer { get; set; } = "answer";
    public string? LastSystemPrompt { get; private set; }
    public string? LastUserMessage { get; private set; }
    public List<ChatMessage> LastHistory { get; private set; } = new();

    public Task<string> ChatAsync(
        string systemPrompt,
        List<ChatMessage> history,
        string userMessage,
        CancellationToken ct = default)
    {
        Record(systemPrompt, history, userMessage);
        return Task.FromResult(Answer);
    }

    public IAsyncEnumerable<string> ChatStreamAsync(
        string systemPrompt,
        List<ChatMessage> history,
        string userMessage,
        CancellationToken ct = default)
    {
        Record(systemPrompt, history, userMessage);
        return Stream(Answer);
    }

    private void Record(string systemPrompt, List<ChatMessage> history, string userMessage)
    {
        LastSystemPrompt = systemPrompt;
        LastHistory = history;
        LastUserMessage = userMessage;
    }

    private static async IAsyncEnumerable<string> Stream(string answer)
    {
        await Task.Yield();
        yield return answer;
    }
}

/// <summary>Transcription double: returns the result the test configured.</summary>
internal class FakeAudioTranscriptionService : IAudioTranscriptionService
{
    public TranscriptionResult Result { get; set; } = new()
    {
        Text = "نص صوتي",
        Language = "ar",
        DurationSeconds = 12.5
    };

    public string LastFileName { get; private set; } = string.Empty;

    public Task<TranscriptionResult> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string mimeType,
        CancellationToken ct = default)
    {
        LastFileName = fileName;
        return Task.FromResult(Result);
    }
}
