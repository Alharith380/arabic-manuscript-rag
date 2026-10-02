using System.Text.Json;
using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Enums;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ManuscriptRag.Infrastructure.Persistence.Repositories;

public class DocumentRepository : IDocumentRepository
{
    private readonly AppDbContext _context;

    public DocumentRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Document?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Documents.FindAsync(new object[] { id }, ct);
    }

    public async Task<Document?> GetByContentHashAsync(string contentHash, CancellationToken ct = default)
    {
        return await _context.Documents
            .FirstOrDefaultAsync(d => d.ContentHash == contentHash, ct);
    }

    public async Task<IReadOnlyList<Document>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Documents
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task SaveAsync(Document document, CancellationToken ct = default)
    {
        var existing = await _context.Documents.FindAsync(new object[] { document.Id }, ct);

        if (existing is null)
        {
            _context.Documents.Add(document);
        }

        await _context.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var document = await _context.Documents.FindAsync(new object[] { id }, ct);
        if (document is not null)
        {
            _context.Documents.Remove(document);
            await _context.SaveChangesAsync(ct);
        }
    }
}
