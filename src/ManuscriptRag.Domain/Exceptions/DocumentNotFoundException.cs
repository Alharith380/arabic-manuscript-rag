namespace ManuscriptRag.Domain.Exceptions;

public class DocumentNotFoundException : DomainException
{
    public DocumentNotFoundException(Guid id)
        : base($"Document with ID '{id}' was not found.") { }
}
