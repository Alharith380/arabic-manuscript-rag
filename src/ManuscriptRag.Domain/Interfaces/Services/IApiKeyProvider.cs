namespace ManuscriptRag.Domain.Interfaces.Services;

/// <summary>
/// Abstraction over storage/retrieval of the Mistral API key.
/// Application depends on this abstraction; infrastructure provides the
/// concrete secure storage. Designed as single-user for now but shaped so
/// multi-user/tenant storage can be added later without touching Application.
/// </summary>
public interface IApiKeyProvider
{
    /// <summary>Returns the raw configured API key, or null when not set.</summary>
    string? GetApiKey();

    /// <summary>Stores the API key. Returns true on success.</summary>
    bool SetApiKey(string apiKey);

    /// <summary>Whether a non-empty key is currently available.</summary>
    bool IsConfigured();
}
