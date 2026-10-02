using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Configuration;

namespace ManuscriptRag.Infrastructure.Storage;

public class ApiKeyProvider : IApiKeyProvider
{
    private string? _apiKey;

    public ApiKeyProvider(IConfiguration configuration)
    {
        _apiKey = Environment.GetEnvironmentVariable("MISTRAL_API_KEY");

        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            _apiKey = configuration["Mistral:ApiKey"];
        }
    }

    public string? GetApiKey() => _apiKey;

    public bool SetApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return false;
        }

        _apiKey = apiKey;
        return true;
    }

    public bool IsConfigured() => !string.IsNullOrWhiteSpace(_apiKey);
}
