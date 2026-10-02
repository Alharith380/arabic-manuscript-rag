namespace ManuscriptRag.API.Middleware;

public class ApiKeyValidationMiddleware
{
    private readonly RequestDelegate _next;

    public ApiKeyValidationMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip for non-API paths
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await _next(context);
            return;
        }

        // Skip for settings endpoint (used to set the key)
        if (context.Request.Path.StartsWithSegments("/api/settings"))
        {
            await _next(context);
            return;
        }

        var apiKeyProvider = context.RequestServices.GetRequiredService<ManuscriptRag.Domain.Interfaces.Services.IApiKeyProvider>();
        if (!apiKeyProvider.IsConfigured())
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsJsonAsync(new
            {
                status = 400,
                title = "API Key Not Configured",
                detail = "Mistral API key is not configured. Please set it via POST /api/settings/api-key."
            });
            return;
        }

        await _next(context);
    }
}
