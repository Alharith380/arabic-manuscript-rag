using ManuscriptRag.Application.Common.Interfaces;
using ManuscriptRag.Domain.Interfaces.Repositories;

namespace ManuscriptRag.Application.UseCases.Documents.GetDocuments;

public class GetDocumentsQueryHandler
    : IQueryHandler<GetDocumentsQuery, List<DocumentDto>>
{
    private readonly IDocumentRepository _documentRepo;

    public GetDocumentsQueryHandler(IDocumentRepository documentRepo)
    {
        _documentRepo = documentRepo;
    }

    public async Task<List<DocumentDto>> Handle(
        GetDocumentsQuery query,
        CancellationToken ct)
    {
        var documents = await _documentRepo.GetAllAsync(ct);

        return documents.Select(d => new DocumentDto(
            d.Id,
            d.FileName,
            d.Status.ToString(),
            d.ExtractedText,
            d.CreatedAt,
            d.ProcessedAt,
            d.Chunks.Count
        )).ToList();
    }
}
