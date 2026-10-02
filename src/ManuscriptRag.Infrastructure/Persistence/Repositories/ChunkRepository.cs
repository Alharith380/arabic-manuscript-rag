using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ManuscriptRag.Infrastructure.Persistence.Repositories;

public class ChunkRepository : IChunkRepository
{
    private readonly AppDbContext _context;

    public ChunkRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<DocumentChunk>> GetByDocumentIdAsync(
        Guid documentId,
        CancellationToken ct = default)
    {
        return await _context.Chunks
            .Where(c => c.DocumentId == documentId)
            .OrderBy(c => c.ChunkIndex)
            .ToListAsync(ct);
    }

    public async Task<List<DocumentChunk>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Chunks.ToListAsync(ct);
    }

    public async Task SaveRangeAsync(List<DocumentChunk> chunks, CancellationToken ct = default)
    {
        _context.Chunks.AddRange(chunks);
        await _context.SaveChangesAsync(ct);
    }

    public async Task DeleteByDocumentIdAsync(Guid documentId, CancellationToken ct = default)
    {
        var chunks = await _context.Chunks
            .Where(c => c.DocumentId == documentId)
            .ToListAsync(ct);

        _context.Chunks.RemoveRange(chunks);
        await _context.SaveChangesAsync(ct);
    }
}
