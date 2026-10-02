namespace ManuscriptRag.Application.Common.Exceptions;

public class ValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationException(IDictionary<string, string[]> errors)
        : base("Validation failed.")
    {
        Errors = errors as IReadOnlyDictionary<string, string[]> ?? new Dictionary<string, string[]>(errors);
    }
}
