using ManuscriptRag.Application.Common.Exceptions;
using ManuscriptRag.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Diagnostics;

namespace ManuscriptRag.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            DocumentNotFoundException ex => (HttpStatusCode.NotFound, "Document Not Found", ex.Message),
            ApiKeyNotConfiguredException => (HttpStatusCode.BadRequest, "API Key Not Configured", "Mistral API key is not configured. Please set it via POST /api/settings/api-key."),
            ValidationException ex => (HttpStatusCode.BadRequest, "Validation Error",
                string.Join("; ", ex.Errors.SelectMany(e => e.Value))),
            DomainException ex => (HttpStatusCode.BadRequest, "Domain Error", ex.Message),
            OperationCanceledException => (HttpStatusCode.ServiceUnavailable, "Request Cancelled", "The request was cancelled."),
            _ => (HttpStatusCode.InternalServerError, "Internal Server Error", "An unexpected error occurred.")
        };

        var problem = new ProblemDetails
        {
            Status = (int)statusCode,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.com/{(int)statusCode}",
            Instance = context.Request.Path
        };

        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        problem.Extensions["traceId"] = traceId;

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = (int)statusCode;

        await context.Response.WriteAsJsonAsync(problem);
    }
}
