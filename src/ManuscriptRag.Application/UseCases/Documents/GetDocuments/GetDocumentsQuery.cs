using ManuscriptRag.Application.Common.Interfaces;

namespace ManuscriptRag.Application.UseCases.Documents.GetDocuments;

public record GetDocumentsQuery() : IQuery<List<DocumentDto>>;
