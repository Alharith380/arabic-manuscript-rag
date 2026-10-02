using ManuscriptRag.Domain.Entities;

namespace ManuscriptRag.Domain.Interfaces.Repositories;

public interface ITranscriptRepository
{
    Task<IReadOnlyList<Transcript>> GetAllAsync(CancellationToken ct = default);
    Task SaveAsync(Transcript transcript, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}