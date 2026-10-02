using ManuscriptRag.Application.Common.Interfaces;
using ManuscriptRag.Domain.Exceptions;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ManuscriptRag.Application.UseCases.Documents.DeleteDocument;

public class DeleteDocumentCommandHandler
    : ICommandHandler<DeleteDocumentCommand, Unit>
{
    private readonly IDocumentRepository _documentRepo;
    private readonly IChunkRepository _chunkRepo;
    private readonly IVectorStoreService _vectorStore;
    private readonly IFileStorage _fileStorage;
    private readonly ILogger<DeleteDocumentCommandHandler> _logger;

    public DeleteDocumentCommandHandler(
        IDocumentRepository documentRepo,
        IChunkRepository chunkRepo,
        IVectorStoreService vectorStore,
        IFileStorage fileStorage,
        ILogger<DeleteDocumentCommandHandler> logger)
    {
        _documentRepo = documentRepo;
        _chunkRepo = chunkRepo;
        _vectorStore = vectorStore;
        _fileStorage = fileStorage;
        _logger = logger;
    }

    public async Task<Unit> Handle(DeleteDocumentCommand cmd, CancellationToken ct)
    {
        var document = await _documentRepo.GetByIdAsync(cmd.DocumentId, ct)
            ?? throw new DocumentNotFoundException(cmd.DocumentId);

        _logger.LogInformation("Deleting document {DocumentId} ({FileName})", document.Id, document.FileName);

        // Delete vector store chunks
        await _vectorStore.DeleteByDocumentAsync(document.Id, ct);

        // Delete DB chunks
        await _chunkRepo.DeleteByDocumentIdAsync(document.Id, ct);

        // Delete stored file
        if (!string.IsNullOrWhiteSpace(document.ImagePath))
        {
            try
            {
                await _fileStorage.DeleteAsync(document.ImagePath, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete stored file {Path} for document {DocumentId}",
                    document.ImagePath, document.Id);
            }
        }

        // Delete document record
        await _documentRepo.DeleteAsync(document.Id, ct);

        _logger.LogInformation("Document {DocumentId} deleted successfully", document.Id);

        return Unit.Value;
    }
}
