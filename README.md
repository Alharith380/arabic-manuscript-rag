# ManuscriptRag — OCR & RAG System for Arabic Manuscripts

[![CI](https://github.com/Alharith380/arabic-manuscript-rag/actions/workflows/ci.yml/badge.svg)](https://github.com/Alharith380/arabic-manuscript-rag/actions/workflows/ci.yml) [![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

Turn images of Arabic manuscripts into a searchable, queryable knowledge base. Upload a photo or scan, the system cleans it, extracts the text with OCR, and lets you **search it semantically and chat with it** — in natural language, in Arabic.

---

## Why this system exists

Arabic manuscripts — the main surviving carrier of centuries of scholarship — are mostly locked inside images and scanned PDFs. You cannot search them, quote them, or ask them a question. A scholar looking for a specific concept across a digitized collection is forced to scroll through page after page.

**ManuscriptRag** closes that gap:

| Before | After |
|--------|-------|
| A manuscript is a folder of raw photos | One indexed, structured knowledge base |
| Finding a passage = manual scrolling | Semantic search in natural language |
| Reading every page to extract one idea | Chat with your collection and get cited answers |
| Scans are tilted, dark, double-page spreads | Automatic image pre-processing before OCR |

### Who it serves

- **Researchers & scholars** — search across a manuscript collection without opening each file.
- **Libraries & archives** — digitize and index holdings with a self-hosted, API-first stack.
- **Students** — ask questions in plain Arabic and get answers sourced from the original pages.
- **Developers** — a clean .NET 8 architecture with pluggable skills, exposed through a REST API.

---

## What the system does

```
Image upload
   │
   ▼
① Pre-process      grayscale · auto-orientation · border/frame trim · deskew (±8°)
                    split open-book spreads into two pages · contrast normalisation
   │
   ▼
② OCR              Mistral OCR (mistral-ocr-latest) — one logical page per call
   │
   ▼
③ Chunk            text split into overlapping chunks with exact page offsets
   │
   ▼
④ Embed & index    mistral-embed (1024-dim) → Qdrant vector store
   │
   ▼
⑤ Serve            semantic search · RAG chat · skills · voice · export
```

### Features

- **📤 OCR upload** — drop in an image, get structured text back, with automatic image clean-up first (tilt, borders, double pages, contrast).
- **🔍 Semantic search** — find passages by meaning, not keywords (`POST /api/chat/search`).
- **💬 RAG chat** — ask questions about your collection; answers cite document, page and relevance score, with an anti-hallucination prompt that refuses when the context is insufficient (`POST /api/chat`, streaming at `/api/chat/stream`).
- **🧩 Skills** — an extensible pipeline: `summarize`, `translate`, `extract-entities`, `classify`, plus four Arabic-specific OCR skills (`arabic-sanad`, `arabic-fiqa`, `arabic-normalize`, `arabic-ocr-quality`).
- **🎙️ Voice** — transcribe spoken queries through a local Whisper endpoint.
- **📦 Knowledge-base export** — export the whole index (`GET /api/export/knowledge-base`).
- **📊 Dashboard** — document counts, processing status, collection stats.
- **🛡️ Production concerns** — rate limiting, RFC 7807 error responses, retry with backoff on the Mistral API, graceful failures (a document never gets stuck in `Processing`), and no secret ever committed to git.

### Frontend

A dependency-free SPA served by the API at `http://localhost:5211/` with seven pages:
**dashboard · OCR upload · documents · chat · voice · skills · settings**.

---

## Installation

### Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker](https://docs.docker.com/get-docker/) (optional, for Qdrant + one-command deploy)
- A [Mistral AI](https://console.mistral.ai/) API key

### Option 1 — run locally (simplest)

```bash
git clone https://github.com/Alharith380/arabic-manuscript-rag.git
cd arabic-manuscript-rag

dotnet build
dotnet run --project src/ManuscriptRag.API
```

- Frontend: http://localhost:5211/
- Swagger:  http://localhost:5211/swagger

This runs with the **InMemory** vector store — nothing extra to install, but the index is lost on restart.

### Option 2 — run with Docker (production-style)

```bash
MISTRAL_API_KEY=your-key docker compose up -d --build
```

- API + frontend: http://localhost:5211/
- Qdrant dashboard: http://localhost:6333/dashboard

Compose runs the API against **Qdrant** and persists SQLite + uploads on named volumes.

### First-run step (required)

Until an API key is configured, every `/api/*` endpoint answers `400 API Key Not Configured`.
Set the key once — either:

```bash
curl -X POST http://localhost:5211/api/settings/api-key \
  -H "Content-Type: application/json" \
  -d '{"apiKey":"YOUR_MISTRAL_KEY"}'
```

…or open the **Settings** page in the frontend and paste the key there.

The key can also be provided up front via the `MISTRAL_API_KEY` environment variable
(or `Mistral:ApiKey` in `appsettings.json`).

---

## How to use it

1. **Set the API key** (see above).
2. **Upload** — open the *OCR upload* page, drop an image of a manuscript page and submit it. The document moves through `Processing` → `Completed` (or `Failed` with a readable reason).
3. **Browse** — the *Documents* page lists everything with its status; open a document to see the extracted text.
4. **Search & chat** — ask questions in Arabic on the *Chat* page; answers come back with their sources (document, page, relevance score).
5. **Skills** — run `summarize`, `translate`, etc. from the *Skills* page, or via `POST /api/skills/{name}/execute`.
6. **Export** — download the full knowledge base as JSON.

### Main API endpoints

| Method | Endpoint | Purpose |
|--------|----------|---------|
| `POST` | `/api/documents/process` | Upload + OCR + index an image |
| `GET` | `/api/documents` · `/api/documents/{id}` | List / inspect documents |
| `DELETE` | `/api/documents/{id}` | Remove a document |
| `POST` | `/api/chat` · `/api/chat/stream` | RAG chat (JSON / SSE) |
| `POST` | `/api/chat/search` | Semantic search |
| `POST` | `/api/audio/transcribe` | Voice transcription |
| `GET` / `POST` | `/api/skills` · `/api/skills/{name}/execute` | List / run skills |
| `GET` | `/api/export/knowledge-base` | Export the index |
| `POST` / `GET` | `/api/settings/api-key` · `/api/settings/stats` | Set key / collection stats |

---

## Configuration & secrets

No secret is ever tracked by git.

| Secret | Config key | Where to set it |
|--------|-----------|-----------------|
| Mistral API key | `Mistral:ApiKey` | env `MISTRAL_API_KEY`, or `POST /api/settings/api-key` |
| Skills AES key | `Skills:EncryptionKey` | env `Skills__EncryptionKey`, `dotnet user-secrets`, or compose `SKILLS_ENCRYPTION_KEY` |
| Qdrant API key (optional) | `VectorStore:QdrantApiKey` | env `VectorStore__QdrantApiKey` |

> **Note:** the four Arabic OCR skills (`arabic-sanad`, `arabic-fiqa`, `arabic-normalize`,
> `arabic-ocr-quality`) are only registered when `Skills:EncryptionKey` is set; without it the API
> still works and simply omits them.

### Vector store

| Provider | When | Notes |
|----------|------|-------|
| `InMemory` | local development, tests | lost on restart |
| `Qdrant` | production | collection created on first use (1024-dim, cosine distance) |

`VectorStore:QdrantUrl` must point to the **gRPC** port — `http://localhost:6334`, or
`http://qdrant:6334` inside compose. Port `6333` is REST/dashboard only; the .NET client fails with
an HTTP/2 protocol error if pointed at it.

Everything else (chunk size/overlap, top-K, rate limits, image pre-processing steps, model names)
lives in `src/ManuscriptRag.API/appsettings.json`.

---

## Testing

```bash
dotnet test          # 87 tests — no network, no API key, no image fixtures needed
```

| Project | Tests | Coverage |
|---------|-------|----------|
| `ManuscriptRag.Application.Tests` | 47 | document pipeline, RAG chat, voice transcription, prompt builder, chunking |
| `ManuscriptRag.Infrastructure.Tests` | 40 | image pre-processing chain (deskew, orientation, spread split…) + vector store adapters |
| `ManuscriptRag.Skills.Tests` | — | skill registration (Arabic skills are registered only when the encryption key is set) |

HTTP smoke test against a running stack (Qdrant required):

```powershell
dotnet build
powershell -NoProfile -ExecutionPolicy Bypass -File .\smoke_test.ps1
```

---

## Project structure

```
ManuscriptRag.sln
├── src/
│   ├── ManuscriptRag.Domain/           Entities, interfaces, exceptions
│   ├── ManuscriptRag.Application/      Use cases (MediatR), validation, RAG logic
│   ├── ManuscriptRag.Infrastructure/   Mistral, Whisper, EF Core, Qdrant, imaging
│   ├── ManuscriptRag.API/              Controllers, middleware, Swagger, config
│   └── ManuscriptRag.Skills/           Extensible skill system
├── tests/                              xUnit test suites
├── frontend/                           Static SPA served by the API (no dependencies)
├── docs/architecture.md                Architecture & data-flow details
├── Dockerfile
└── docker-compose.yml
```

Want to add a skill? Implement `ISkill`, register it in
`src/ManuscriptRag.Skills/DependencyInjection.cs`, then call `POST /api/skills/{name}/execute`.
See [docs/architecture.md](docs/architecture.md) for the full design.

---

Built with **.NET 8** · **Mistral AI** · **Qdrant** · **EF Core + SQLite** · **xUnit**.

## License

MIT — see [LICENSE](LICENSE).
