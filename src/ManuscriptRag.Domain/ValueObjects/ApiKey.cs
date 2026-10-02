namespace ManuscriptRag.Domain.ValueObjects;

public record ApiKey(string Value)
{
    public string Masked => Value.Length > 8
        ? $"{Value[..4]}****{Value[^4..]}"
        : "****";

    public static ApiKey? Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return new ApiKey(value.Trim());
    }
}
