using System.Text;
using System.Text.Json;
using ManuscriptRag.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace ManuscriptRag.Infrastructure.ExternalServices.Mistral;

public class MistralApiClient
{
    private readonly HttpClient _httpClient;
    private readonly Func<string?> _getApiKey;
    private readonly ILogger<MistralApiClient> _logger;

    /// <summary>
    /// Shared by every Mistral call; internal so tests can assert the exact wire format of the
    /// request models (a wrong field name fails the whole call).
    /// </summary>
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    private const int MaxRetries = 3;

    public MistralApiClient(
        HttpClient httpClient,
        Func<string?> getApiKey,
        ILogger<MistralApiClient> logger)
    {
        _httpClient = httpClient;
        _getApiKey = getApiKey;
        _logger = logger;
    }

    private string? EnsureApiKey()
    {
        var key = _getApiKey();
        if (string.IsNullOrWhiteSpace(key))
            throw new ApiKeyNotConfiguredException();
        return key;
    }

    public async Task<TResponse> PostAsync<TResponse>(
        string endpoint,
        object request,
        CancellationToken ct = default)
    {
        var key = EnsureApiKey()!;

        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint);
                httpReq.Content = new StringContent(
                    JsonSerializer.Serialize(request, JsonOptions),
                    Encoding.UTF8,
                    "application/json");
                httpReq.Headers.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);

                var response = await _httpClient.SendAsync(httpReq, ct);

                if ((int)response.StatusCode == 429)
                {
                    var retryAfter = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(attempt * 2);
                    _logger.LogWarning("Rate limited. Waiting {Delay}s before retry {Attempt}/{MaxRetries}",
                        retryAfter.TotalSeconds, attempt, MaxRetries);
                    await Task.Delay(retryAfter, ct);
                    continue;
                }

                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    throw new ApiKeyNotConfiguredException();

                var responseBody = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                {
                    throw new DomainException(
                        $"Mistral API error ({response.StatusCode}): {responseBody}");
                }

                return JsonSerializer.Deserialize<TResponse>(responseBody, JsonOptions)
                    ?? throw new DomainException("Failed to deserialize Mistral API response.");
            }
            catch (ApiKeyNotConfiguredException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (DomainException) { throw; }
            catch (Exception ex) when (attempt < MaxRetries && IsTransient(ex))
            {
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
                _logger.LogWarning(ex,
                    "Transient error on attempt {Attempt}/{MaxRetries}. Retrying after {Delay}s",
                    attempt, MaxRetries, delay.TotalSeconds);
                await Task.Delay(delay, ct);
            }
        }

        throw new DomainException($"Mistral API failed after {MaxRetries} attempts.");
    }

    public async Task<Stream> PostStreamAsync(
        string endpoint,
        object request,
        CancellationToken ct = default)
    {
        var key = EnsureApiKey()!;

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpReq.Content = new StringContent(
            JsonSerializer.Serialize(request, JsonOptions),
            Encoding.UTF8,
            "application/json");
        httpReq.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);

        var response = await _httpClient.SendAsync(httpReq, HttpCompletionOption.ResponseHeadersRead, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new ApiKeyNotConfiguredException();

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStreamAsync(ct);
    }

    private static bool IsTransient(Exception ex) =>
        ex is HttpRequestException ||
        ex is TimeoutException ||
        (ex.InnerException is HttpRequestException);
}
