using ManuscriptRag.Domain.Entities;

namespace ManuscriptRag.Domain.Interfaces.Repositories;

public interface IChunkRepository
{
    Task<List<DocumentChunk>> GetByDocumentIdAsync(Guid documentId, CancellationToken ct = default);
    Task<List<DocumentChunk>> GetAllAsync(CancellationToken ct = default);
    Task SaveRangeAsync(List<DocumentChunk> chunks, CancellationToken ct = default);
    Task DeleteByDocumentIdAsync(Guid documentId, CancellationToken ct = default);
}
