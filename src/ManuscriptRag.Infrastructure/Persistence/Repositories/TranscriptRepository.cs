using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ManuscriptRag.Infrastructure.Persistence.Repositories;

public class TranscriptRepository : ITranscriptRepository
{
    private readonly AppDbContext _context;

    public TranscriptRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Transcript>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Transcripts
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task SaveAsync(Transcript transcript, CancellationToken ct = default)
    {
        var existing = await _context.Transcripts.FindAsync(new object[] { transcript.Id }, ct);
        if (existing is null)
        {
            _context.Transcripts.Add(transcript);
        }
        await _context.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var transcript = await _context.Transcripts.FindAsync(new object[] { id }, ct);
        if (transcript is not null)
        {
            _context.Transcripts.Remove(transcript);
            await _context.SaveChangesAsync(ct);
        }
    }
}