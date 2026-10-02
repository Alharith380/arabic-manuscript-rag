using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ManuscriptRag.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExportController : ControllerBase
{
    [HttpGet("knowledge-base")]
    public async Task<IActionResult> ExportKnowledgeBase(
        [FromServices] IDocumentRepository documentRepo,
        [FromServices] IChunkRepository chunkRepo,
        [FromServices] ITranscriptRepository transcriptRepo,
        [FromServices] IVectorStoreService vectorStore,
        [FromQuery] string format = "json",
        CancellationToken ct = default)
    {
        var documents = await documentRepo.GetAllAsync(ct);
        var chunks = await chunkRepo.GetAllAsync(ct);
        var transcripts = await transcriptRepo.GetAllAsync(ct);
        var vectorCount = await vectorStore.GetCountAsync(ct);

        var chunksByDocument = chunks
            .GroupBy(c => c.DocumentId)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.ChunkIndex).ToList());

        var docDtos = documents.Select(d => new DocumentExportDto
        {
            Id = d.Id,
            FileName = d.FileName,
            Status = d.Status.ToString(),
            ExtractedText = d.ExtractedText ?? string.Empty,
            CreatedAt = d.CreatedAt,
            ProcessedAt = d.ProcessedAt,
            Chunks = chunksByDocument.TryGetValue(d.Id, out var list)
                ? list.Select(c => new ChunkExportDto
                {
                    ChunkIndex = c.ChunkIndex,
                    PageNumber = c.PageNumber,
                    StartChar = c.StartChar,
                    EndChar = c.EndChar,
                    Text = c.Text
                }).ToList()
                : new List<ChunkExportDto>()
        }).ToList();

        var transcriptDtos = transcripts.Select(t => new TranscriptExportDto
        {
            Id = t.Id,
            FileName = t.FileName,
            MimeType = t.MimeType,
            Language = t.Language,
            DurationSeconds = t.DurationSeconds,
            Text = t.Text,
            CreatedAt = t.CreatedAt
        }).ToList();

        var export = new KnowledgeBaseExportDto
        {
            ExportedAt = DateTime.UtcNow,
            Format = format.ToLowerInvariant(),
            Stats = new ExportStatsDto
            {
                TotalDocuments = documents.Count,
                TotalChunks = chunks.Count,
                TotalTranscripts = transcripts.Count,
                VectorStoreCount = vectorCount
            },
            Documents = docDtos,
            Transcripts = transcriptDtos
        };

        if (format.Equals("markdown", StringComparison.OrdinalIgnoreCase))
        {
            var md = BuildMarkdown(export);
            return File(
                Encoding.UTF8.GetBytes(md),
                "text/markdown; charset=utf-8",
                $"knowledge-base-{DateTime.UtcNow:yyyyMMdd-HHmmss}.md");
        }

        var json = JsonSerializer.Serialize(export, JsonOptions);
        return File(
            Encoding.UTF8.GetBytes(json),
            "application/json; charset=utf-8",
            $"knowledge-base-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
    }

    private static string BuildMarkdown(KnowledgeBaseExportDto export)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# تصدير القاعدة المعرفية - aLown");
        sb.AppendLine();
        sb.AppendLine($"- تاريخ التصدير: {export.ExportedAt:yyyy-MM-dd HH:mm:ss} (UTC)");
        sb.AppendLine($"- المستندات: {export.Stats.TotalDocuments}");
        sb.AppendLine($"- المقاطع: {export.Stats.TotalChunks}");
        sb.AppendLine($"- النصوص الصوتية: {export.Stats.TotalTranscripts}");
        sb.AppendLine($"- المتجهات المخزنة: {export.Stats.VectorStoreCount}");
        sb.AppendLine();

        sb.AppendLine("## المستندات (من الصور)");
        sb.AppendLine();
        foreach (var doc in export.Documents)
        {
            sb.AppendLine($"### {doc.FileName}");
            sb.AppendLine();
            sb.AppendLine($"- الحالة: {doc.Status}");
            sb.AppendLine($"- الإنشاء: {doc.CreatedAt:yyyy-MM-dd HH:mm:ss}");
            if (doc.ProcessedAt is not null)
                sb.AppendLine($"- المعالجة: {doc.ProcessedAt:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(doc.ExtractedText))
            {
                sb.AppendLine("**النص المستخرج:**");
                sb.AppendLine();
                sb.AppendLine("```");
                sb.AppendLine(doc.ExtractedText);
                sb.AppendLine("```");
                sb.AppendLine();
            }

            if (doc.Chunks.Count > 0)
            {
                sb.AppendLine("**المقاطع:**");
                foreach (var chunk in doc.Chunks)
                {
                    var page = chunk.PageNumber is not null ? $" (صفحة {chunk.PageNumber})" : string.Empty;
                    sb.AppendLine($"{chunk.ChunkIndex + 1}{page}: {chunk.Text}");
                    sb.AppendLine();
                }
            }
            sb.AppendLine("---");
            sb.AppendLine();
        }

        sb.AppendLine("## النصوص الصوتية");
        sb.AppendLine();
        if (export.Transcripts.Count == 0)
        {
            sb.AppendLine("لا توجد نصوص صوتية محفوظة بعد.");
            sb.AppendLine();
        }
        else
        {
            foreach (var tr in export.Transcripts)
            {
                sb.AppendLine($"### {tr.FileName}");
                sb.AppendLine();
                sb.AppendLine($"- اللغة: {tr.Language ?? "غير معروفة"}");
                if (tr.DurationSeconds is > 0)
                    sb.AppendLine($"- المدة: {tr.DurationSeconds:0.##} ثانية");
                sb.AppendLine($"- التاريخ: {tr.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine();
                sb.AppendLine("```");
                sb.AppendLine(tr.Text);
                sb.AppendLine("```");
                sb.AppendLine();
                sb.AppendLine("---");
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private class KnowledgeBaseExportDto
    {
        public DateTime ExportedAt { get; set; }
        public string Format { get; set; } = string.Empty;
        public ExportStatsDto Stats { get; set; } = new();
        public List<DocumentExportDto> Documents { get; set; } = new();
        public List<TranscriptExportDto> Transcripts { get; set; } = new();
    }

    private class ExportStatsDto
    {
        public int TotalDocuments { get; set; }
        public int TotalChunks { get; set; }
        public int TotalTranscripts { get; set; }
        public long VectorStoreCount { get; set; }
    }

    private class DocumentExportDto
    {
        public Guid Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string ExtractedText { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
        public List<ChunkExportDto> Chunks { get; set; } = new();
    }

    private class ChunkExportDto
    {
        public int ChunkIndex { get; set; }
        public int? PageNumber { get; set; }
        public int StartChar { get; set; }
        public int EndChar { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    private class TranscriptExportDto
    {
        public Guid Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string MimeType { get; set; } = string.Empty;
        public string? Language { get; set; }
        public double? DurationSeconds { get; set; }
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}