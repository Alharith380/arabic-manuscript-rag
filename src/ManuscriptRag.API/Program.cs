using AspNetCoreRateLimit;
using ManuscriptRag.API.Middleware;
using ManuscriptRag.Application;
using ManuscriptRag.Infrastructure;
using ManuscriptRag.Skills;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var skillsKey = builder.Configuration["Skills:EncryptionKey"]
    ?? Environment.GetEnvironmentVariable("ALOWN_SKILLS_ENC_KEY");

builder.Services.AddSkills(skillsKey);

var frontendRoot = builder.Configuration["Frontend:Path"] ?? "../../frontend";
var frontendPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, frontendRoot));
if (Directory.Exists(frontendPath))
{
    builder.Environment.WebRootPath = frontendPath;
    builder.Environment.WebRootFileProvider = new PhysicalFileProvider(frontendPath);
}

builder.Services.AddMemoryCache();
builder.Services.Configure<IpRateLimitOptions>(builder.Configuration.GetSection("IpRateLimiting"));
builder.Services.Configure<IpRateLimitPolicy>(builder.Configuration.GetSection("IpRateLimitPolicies"));
builder.Services.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();
builder.Services.AddInMemoryRateLimiting();

builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "aLown API",
        Version = "v1",
        Description = "aLown - OCR & RAG System for Manuscript Documents using Mistral AI"
    });
});

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddHealthChecks();

var app = builder.Build();

if (string.IsNullOrWhiteSpace(skillsKey))
{
    app.Services.GetRequiredService<ILogger<Program>>().LogWarning(
        "Skills:EncryptionKey is not configured, so the Arabic OCR skills (arabic-fiqa, "
        + "arabic-normalize, arabic-sanad, arabic-ocr-quality) are disabled. "
        + "Set it with `dotnet user-secrets set \"Skills:EncryptionKey\" \"<base64>\"` in the API "
        + "project, or through the Skills__EncryptionKey / ALOWN_SKILLS_ENC_KEY environment variable. "
        + "The other skills are unaffected.");
}

app.UseDefaultFiles();
app.UseStaticFiles();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ManuscriptRag.Infrastructure.Persistence.AppDbContext>();
    db.Database.EnsureCreated();
    db.Database.ExecuteSqlRaw(
        """
        CREATE TABLE IF NOT EXISTS "Transcripts" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_Transcripts" PRIMARY KEY,
            "FileName" TEXT NOT NULL,
            "MimeType" TEXT NOT NULL,
            "Text" TEXT NOT NULL,
            "Language" TEXT NULL,
            "DurationSeconds" REAL NULL,
            "CreatedAt" TEXT NOT NULL
        )
        """);
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<ApiKeyValidationMiddleware>();
app.UseIpRateLimiting();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "aLown API v1");
});

app.UseCors();
app.MapControllers();
app.MapHealthChecks("/health");
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }