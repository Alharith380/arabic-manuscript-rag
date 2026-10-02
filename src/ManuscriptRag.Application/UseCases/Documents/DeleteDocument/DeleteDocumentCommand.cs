using ManuscriptRag.Application.Common.Interfaces;
using MediatR;

namespace ManuscriptRag.Application.UseCases.Documents.DeleteDocument;

public record DeleteDocumentCommand(Guid DocumentId) : ICommand<Unit>;
