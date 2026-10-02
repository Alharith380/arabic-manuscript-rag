using System.Security.Cryptography;
using System.Text;
using ManuscriptRag.Application.Common.Interfaces;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.Services;
using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Enums;
using ManuscriptRag.Domain.Exceptions;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ManuscriptRag.Application.UseCases.Documents.ProcessImage;

public class ProcessImageCommandHandler
    : ICommandHandler<ProcessImageCommand, ProcessImageResult>
{
    private readonly IDocumentRepository _documentRepo;
    private readonly IChunkRepository _chunkRepo;
    private readonly IImagePreprocessor _imagePreprocessor;
    private readonly IOcrService _ocrService;
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStoreService _vectorStore;
    private readonly IFileStorage _fileStorage;
    private readonly ChunkingService _chunking;
    private readonly MarkdownBlockParser _blockParser;
    private readonly ILogger<ProcessImageCommandHandler> _logger;
    private readonly ChunkingOptions _chunkingOptions;

    public ProcessImageCommandHandler(
        IDocumentRepository documentRepo,
        IChunkRepository chunkRepo,
        IImagePreprocessor imagePreprocessor,
        IOcrService ocrService,
        IEmbeddingService embeddingService,
        IVectorStoreService vectorStore,
        IFileStorage fileStorage,
        ChunkingService chunking,
        MarkdownBlockParser blockParser,
        IOptions<ChunkingOptions> chunkingOptions,
        ILogger<ProcessImageCommandHandler> logger)
    {
        _documentRepo = documentRepo;
        _chunkRepo = chunkRepo;
        _imagePreprocessor = imagePreprocessor;
        _ocrService = ocrService;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _fileStorage = fileStorage;
        _chunking = chunking;
        _blockParser = blockParser;
        _chunkingOptions = chunkingOptions.Value;
        _logger = logger;
    }

    public async Task<ProcessImageResult> Handle(
        ProcessImageCommand cmd,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.FileName))
            throw new DomainException("File name is empty.");

        var contentHash = ComputeHash(cmd.FileContent);
        var existing = await _documentRepo.GetByContentHashAsync(contentHash, ct);
        if (existing is not null)
        {
            _logger.LogInformation(
                "Document with same content hash already exists: {DocumentId} (file {FileName})",
                existing.Id, existing.FileName);
            return new ProcessImageResult(
                existing.Id,
                existing.ExtractedText ?? string.Empty,
                existing.Chunks.Count,
                MapStatus(existing.Status));
        }

        string storedPath = string.Empty;
        var document = Document.Create(cmd.FileName, cmd.FileName);
        document.SetContentHash(contentHash);
        document.MarkAsProcessing();

        try
        {
            _logger.LogInformation(
                "Processing document {DocumentId} (file {FileName})",
                document.Id, cmd.FileName);

            storedPath = await _fileStorage.SaveAsync(
                cmd.FileContent, cmd.FileName, cmd.MimeType, ct);
            document.SetImagePath(storedPath);
            await _documentRepo.SaveAsync(document, ct);

            _logger.LogInformation(
                "Running OCR on document {DocumentId}", document.Id);

            var preprocessed = await _imagePreprocessor.ProcessAsync(cmd.FileContent, cmd.MimeType, ct);

            _logger.LogInformation(
                "Pre-processing for document {DocumentId}: {Notes}",
                document.Id, string.Join("; ", preprocessed.Notes));

            var pageTexts = new List<string>();

            foreach (var page in preprocessed.Pages)
            {
                if (preprocessed.Pages.Count > 1)
                {
                    _logger.LogInformation(
                        "Running OCR on page {PageNumber}/{TotalPages} of document {DocumentId}",
                        page.PageNumber, preprocessed.Pages.Count, document.Id);
                }

                var pageBase64 = Convert.ToBase64String(page.Content);
                var pageResult = await _ocrService.ExtractTextAsync(pageBase64, page.MimeType, ct);

                // A container format (PDF) can still return several pages from a single call.
                if (pageResult.Pages.Count > 0)
                {
                    foreach (var ocrPage in pageResult.Pages)
                    {
                        pageTexts.Add(ocrPage.Markdown ?? string.Empty);
                    }
                }
                else
                {
                    pageTexts.Add(pageResult.Text ?? string.Empty);
                }
            }

            var (ocrText, pageOffsets) = MergePages(pageTexts);

            if (string.IsNullOrWhiteSpace(ocrText))
            {
                document.MarkAsFailed("OCR returned empty text.");
                await _documentRepo.SaveAsync(document, ct);
                return new ProcessImageResult(document.Id, string.Empty, 0, DocumentStatusDto.Failed);
            }

            document.SetExtractedText(ocrText);

            _logger.LogInformation(
                "Splitting text into chunks for document {DocumentId}", document.Id);

            var (specs, parsedBlocks) = BuildChunks(ocrText, pageTexts, pageOffsets);
            var texts = specs.Select(spec => spec.Text).ToList();

            if (!parsedBlocks)
            {
                _logger.LogWarning(
                    "No structural blocks found for document {DocumentId}, falling back to plain text chunking",
                    document.Id);
            }

            document.ClearChunks();
            _logger.LogInformation(
                "Generating embeddings for {Count} chunks", texts.Count);

            var embeddings = await _embeddingService.GenerateEmbeddingsBatchAsync(texts, ct);

            var chunks = new List<DocumentChunk>();
            for (int i = 0; i < texts.Count; i++)
            {
                var spec = specs[i];

                var chunk = DocumentChunk.Create(
                    document.Id,
                    texts[i],
                    embeddings[i],
                    i,
                    spec.StartChar,
                    spec.EndChar,
                    spec.PageNumber);

                chunks.Add(chunk);
                document.AddChunk(chunk);

                await _vectorStore.UpsertAsync(
                    chunk.Id,
                    chunk.Embedding,
                    new Dictionary<string, string>
                    {
                        ["documentId"] = document.Id.ToString(),
                        ["documentName"] = cmd.FileName,
                        ["text"] = chunk.Text,
                        ["chunkIndex"] = chunk.ChunkIndex.ToString(),
                        ["pageNumber"] = chunk.PageNumber?.ToString() ?? string.Empty,
                        ["startChar"] = chunk.StartChar.ToString(),
                        ["endChar"] = chunk.EndChar.ToString(),
                        ["blockKind"] = spec.Kind.ToString(),
                        ["section"] = spec.Section ?? string.Empty,
                        ["blockIndex"] = spec.BlockIndex.ToString()
                    },
                    ct);
            }

            await _chunkRepo.SaveRangeAsync(chunks, ct);

            document.MarkAsCompleted();
            await _documentRepo.SaveAsync(document, ct);

            _logger.LogInformation(
                "Document {DocumentId} processed successfully. {ChunkCount} chunks created.",
                document.Id, texts.Count);

            return new ProcessImageResult(
                document.Id, ocrText, texts.Count, DocumentStatusDto.Completed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Every failure that happens after the document was persisted has to leave a reason:
            // a document stuck in Processing is invisible in the UI and blocks a clean retry.
            // DomainExceptions (invalid/expired API key, provider error responses) are real
            // processing failures, so they are recorded like any other.
            _logger.LogError(ex, "Failed to process document {DocumentId}", document.Id);
            document.MarkAsFailed(ex.Message);
            await _documentRepo.SaveAsync(document, ct);
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Document processing cancelled for {DocumentId}", document.Id);
            document.MarkAsFailed("Processing was cancelled.");
            await _documentRepo.SaveAsync(document, CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Concatenates the OCR text of the pre-processed pages and records where each page starts,
    /// so chunk offsets point at the exact characters of the merged document instead of relying
    /// on a text search.
    /// </summary>
    private static (string Text, List<int> PageOffsets) MergePages(IReadOnlyList<string> pageTexts)
    {
        var builder = new StringBuilder();
        var offsets = new List<int>(pageTexts.Count);

        foreach (var pageText in pageTexts)
        {
            if (builder.Length > 0 && pageText.Length > 0)
                builder.Append("\n\n");

            offsets.Add(builder.Length);
            builder.Append(pageText);
        }

        return (builder.ToString(), offsets);
    }

    /// <summary>
    /// Parses the markdown of every OCR page into structural blocks and chunks the blocks, so
    /// tables, marginal notes and footnotes never end up inside a paragraph chunk.
    /// Falls back to plain text chunking when a provider returns text without any page markdown.
    /// </summary>
    /// <returns>The chunk specifications and whether they came from parsed blocks.</returns>
    private (List<BlockChunk> Specs, bool ParsedBlocks) BuildChunks(
        string mergedText,
        IReadOnlyList<string> pageTexts,
        IReadOnlyList<int> pageOffsets)
    {
        var blocks = new List<DocumentBlock>();

        for (var index = 0; index < pageTexts.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(pageTexts[index]))
                continue;

            var offset = index < pageOffsets.Count ? pageOffsets[index] : 0;
            blocks.AddRange(_blockParser.Parse(pageTexts[index], index + 1, offset));
        }

        var specs = _chunking.SplitBlocks(mergedText, blocks);

        return specs.Count > 0
            ? (specs, true)
            : (BuildFallbackChunks(mergedText), false);
    }

    /// <summary>Plain text chunking, used only when no structural block could be parsed.</summary>
    private List<BlockChunk> BuildFallbackChunks(string mergedText)
    {
        var specs = new List<BlockChunk>();

        if (string.IsNullOrWhiteSpace(mergedText))
            return specs;

        foreach (var chunk in _chunking.Split(mergedText))
        {
            specs.Add(new BlockChunk
            {
                Text = chunk.Text,
                StartChar = chunk.StartChar,
                EndChar = chunk.EndChar,
                PageNumber = null,
                Kind = BlockKind.Paragraph
            });
        }

        return specs;
    }

    private static string ComputeHash(byte[] data)
    {
        var hash = SHA256.HashData(data);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>Reports the status a stored document actually has (a duplicate may have failed).</summary>
    private static DocumentStatusDto MapStatus(DocumentStatus status) => status switch
    {
        DocumentStatus.Pending => DocumentStatusDto.Pending,
        DocumentStatus.Processing => DocumentStatusDto.Processing,
        DocumentStatus.Failed => DocumentStatusDto.Failed,
        _ => DocumentStatusDto.Completed
    };
}