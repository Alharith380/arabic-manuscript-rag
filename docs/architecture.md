# Architecture — ManuscriptRag

## Clean Architecture Overview

The solution follows Clean Architecture with strict dependency direction:

```
API → Application → Domain ← Infrastructure
                  → Skills
```

- **Domain** has zero external dependencies. Defines entities, value objects, enums, interfaces (ports), exceptions.
- **Application** depends only on Domain. Contains use cases via MediatR, validation (FluentValidation), services (Chunking, PromptBuilder), and configuration options.
- **Infrastructure** implements Domain interfaces (adapters). Mistral API clients, EF Core + SQLite, Qdrant vector store, file storage.
- **API** is the composition root. Controllers, middleware, Program.cs wiring, Swagger.
- **Skills** is a pluggable extension layer. Implements `ISkill` interface.

### Key Principles

1. **Dependency Inversion**: Application defines abstractions (interfaces). Infrastructure provides concrete implementations.
2. **Options Pattern**: All configuration uses `IOptions<T>` for testability and separation.
3. **No Leaking**: Infrastructure details (Mistral, HTTP, Qdrant, EF Core) never appear in Application or Domain.

## Data Flow

### Document Processing

```
POST /api/documents/process (IFormFile)
    ↓
DocumentsController validates (size, MIME type)
    ↓
ProcessImageCommandHandler
    ├─ IFileStorage.SaveAsync (store original file)
    ├─ IDocumentRepository.SaveAsync (create document record)
    ├─ IImagePreprocessor.ProcessAsync → PreprocessedDocument (1..N logical pages)
    │     └─ per page: IOcrService.ExtractTextAsync → text + page number
    ├─ ChunkingService.Split (word/sentence boundaries, exact page offsets)
    ├─ IEmbeddingService.GenerateEmbeddingsBatchAsync
    ├─ IVectorStoreService.UpsertAsync × N chunks
    ├─ IChunkRepository.SaveRangeAsync
    └─ IDocumentRepository.SaveAsync (mark completed)
```

### Image Pre-processing

Real inputs differ (handwritten double page spreads, tables, framed prints, phone photos of old
paper), so the uploaded sheet is normalised before OCR. `IImagePreprocessor` (Domain port) is
implemented by `ImageSharpPreprocessor` (Infrastructure) and runs this best effort chain:

| Step | What it does | Option |
|------|--------------|--------|
| Decode + shrink | Grayscale conversion, longest side capped | `MaxDimension` |
| Orientation | Picks 0/90/180/270 from line structure + ink mass inside text lines | `AutoOrient`, `OrientationEvidenceRatio`, `OrientationFlipMargin` |
| Content box | Drops solid scanner background, trims printed frame rules, keeps marginalia | `CropBorders`, `CropPaddingPercent`, `CropInkThresholdRatio` |
| Deskew | Sheared projection profile search (−8°..8°, 0.5° then 0.1°) | `Deskew`, `MaxSkewDegrees`, `MinSkewDegrees` |
| Spread split | Spine shadow or light gutter → two pages per sheet | `SplitSpreadPages`, `SplitMinAspectRatio`, `SplitSearchBandPercent`, `SplitMinPageInkShare` |
| Contrast | Percentile stretch, optional gamma, optional binarisation | `NormalizeContrast`, `ContrastGamma`, `Binarize` |
| Encode | JPEG (default) or PNG | `OutputFormat`, `OutputQuality` |

Design rules:

- **Measure cheap, apply full**: every measurement (orientation, content box, skew, fold) runs on a
  downscaled copy (≤ 1000 px) and is then applied to the full resolution sheet.
- **Best effort, never fatal**: content that cannot be decoded, or that the provider parses itself
  (PDF), is forwarded untouched as a single page; a failed step only shows up in
  `PreprocessedDocument.Notes`.
- **Each OCR call sees one page**, so `ProcessImageCommandHandler` merges the per page text and
  records exact page start offsets for chunk metadata (no text search needed).


### RAG Chat

```
POST /api/chat { message, history }
    ↓
SendMessageCommandHandler
    ├─ IEmbeddingService.GenerateEmbeddingAsync (question)
    ├─ IVectorStoreService.SearchAsync (TopK + MinimumScore filter)
    ├─ PromptBuilderService.FormatContextForPrompt (source metadata)
    ├─ PromptBuilderService.BuildRagPrompt (anti-hallucination)
    ├─ Filter & limit conversation history
    └─ IChatService.ChatAsync → Answer + Sources
```

### Audio Transcription

```
POST /api/audio/transcribe (IFormFile)
    ↓
AudioController validates (size, MIME type: audio/*, video/mp4, video/webm, video/ogg)
    ↓
TranscribeAudioCommandHandler
    ├─ IAudioTranscriptionService.TranscribeAsync (Whisper, WhisperApi:BaseUrl)
    ├─ ITranscriptRepository.SaveAsync (empty transcripts are not stored)
    ├─ when SearchAfterTranscription: IEmbeddingService.GenerateEmbeddingAsync
    │                                  + IVectorStoreService.SearchAsync (TopK)
    └─ Transcript + matching chunks (document, page, score)
```

### Knowledge Base Export

```
GET /api/export/knowledge-base?format=json|markdown
    ↓
ExportController reads documents, chunks, transcripts and the vector count
    ↓
JSON (camelCase, unescaped Arabic) or Markdown download with the same content
```

## Vector Store Strategy

```
IVectorStoreService
    ├── InMemoryVectorStore  (development/testing)
    └── QdrantVectorStore    (production)
```

Switch via `VectorStore:Provider` in appsettings.json (or `VectorStore__Provider` in the
environment / docker-compose):

- `"InMemory"` — in-process cosine similarity search, lost on restart
- `"Qdrant"` — external Qdrant vector database

Qdrant settings: `VectorStore:QdrantUrl` (the gRPC endpoint — `http://localhost:6334`, or
`http://qdrant:6334` in compose; port 6333 is REST/dashboard only),
`VectorStore:QdrantApiKey` (optional), `VectorStore:CollectionName` and
`VectorStore:VectorDimensions` (1024 matches `mistral-embed`).

`QdrantVectorStore` creates the collection on first use (cosine distance) so a fresh Qdrant
instance needs no manual setup, and degrades instead of failing the request: a health check that
cannot reach the server reports `false`, a count reports `0` and a search returns no results.

## API Key Management

```
IApiKeyProvider (Domain interface)
    └── ApiKeyProvider (Infrastructure)
        ├── Environment variable: MISTRAL_API_KEY (highest priority)
        └── Config section: Mistral:ApiKey
```

- Never logged, never exposed in API responses
- Never returned in Swagger or exceptions
- Checked on startup via middleware

### Skills encryption key

`Skills:EncryptionKey` decrypts the prompts of the four Arabic OCR skills. It is read from
configuration (which already merges the `Skills__EncryptionKey` environment variable), from
`dotnet user-secrets` when the host runs in `Development`, or from the `ALOWN_SKILLS_ENC_KEY`
environment variable — and it is never written to a tracked file.

`AddSkills(string? encryptionKey)` registers the Arabic skills **only** when a key is present.
`SkillCipherKey` is a constructor requirement of `ArabicOcrSkillBase`, so registering them without
one would make resolving `IEnumerable<ISkill>` throw and turn `GET /api/skills` into a 500 for the
whole catalog instead of a partial list. With a missing key the endpoint returns the four skills
that do not need it and the host logs a warning naming the disabled ones.
`ManuscriptRag.Skills.Tests` pins both the missing-key and the present-key registration.

## Error Handling

All errors return RFC 7807 ProblemDetails:

```json
{
  "status": 400,
  "title": "Domain Error",
  "detail": "OCR returned empty text.",
  "type": "https://httpstatuses.com/400",
  "traceId": "abc123"
}
```

No stack traces, no internal details, no API keys in responses.

## Resilience

- **MistralApiClient**: Retry with exponential backoff (3 attempts), timeout via CancellationToken, HTTP status code mapping
- **Rate limiting**: 429 → retry with Retry-After header
- **Cancellation**: Full CancellationToken propagation from controller to HTTP call
- **Graceful failures**: Documents marked as Failed with FailureReason, never stuck in Processing.
  This includes `DomainException` failures that arrive *after* processing started — an invalid or
  rejected API key (`401` from Mistral) and provider error responses are recorded on the document
  the same way, so a retry is visible in the UI and the failure reason can be read from
  `GET /api/documents/{id}`. Validation errors thrown before the document is persisted
  (empty file name) never create a record at all.

## RAG Quality

- **Anti-hallucination prompt**: Instructs model to refuse when context insufficient
- **MinimumScore threshold**: Weak search results filtered before sending to LLM
- **Source metadata**: Document name, page number, chunk index, relevance score included in context
- **History limit**: Configurable maximum conversation history to prevent context overflow
- **Message length validation**: Prevents oversized inputs

## Testing

| Project | Tests | Scope |
|---------|-------|-------|
| `ManuscriptRag.Application.Tests` | 47 | `MarkdownBlockParser`, `ChunkingService.SplitBlocks`, `PromptBuilderService` and the use case handlers for documents, chat and audio |
| `ManuscriptRag.Infrastructure.Tests` | 40 | the imaging chain on synthetic sheets, plus vector store registration and Qdrant failure behaviour |

All tests use xUnit + FluentAssertions with hand written test doubles for the ports (no mocking
framework), so they run without network access, without a Mistral key and without image fixtures.
`ProcessImageCommandHandlerTests` covers the whole ordered pipeline
(`pre-process → OCR → page merge → blocks → chunks → embeddings → vector store → database`) and
asserts the guarantees the rest of the system relies on: exact chunk offsets, per page metadata,
structural block kinds on every vector, content-hash de-duplication, and documents that end as
`Failed` with a reason instead of staying in `Processing`.

## Docker

```yaml
services:
  api:        .NET 8 API (port 5211)
  qdrant:     Qdrant vector DB (port 6333)
```

Volumes persist data across container restarts.
