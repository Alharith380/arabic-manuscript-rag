namespace ManuscriptRag.Domain.Exceptions;

public class ApiKeyNotConfiguredException : DomainException
{
    public ApiKeyNotConfiguredException()
        : base("Mistral API key is not configured. Please set it via Settings.") { }
}
