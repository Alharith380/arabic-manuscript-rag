using ManuscriptRag.Application.Common.Interfaces;
using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Application.UseCases.Chat.SearchDocuments;

public record SearchQuery(
    string Query,
    int TopK = 5
) : IQuery<List<SearchResultDto>>;

public record SearchResultDto(
    Guid DocumentId,
    string DocumentName,
    int ChunkIndex,
    int? PageNumber,
    int StartChar,
    int EndChar,
    float Score,
    string Text,
    string BlockKind = "",
    string? Section = null
);

public class SearchQueryHandler
    : IQueryHandler<SearchQuery, List<SearchResultDto>>
{
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStoreService _vectorStore;

    public SearchQueryHandler(
        IEmbeddingService embeddingService,
        IVectorStoreService vectorStore)
    {
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
    }

    public async Task<List<SearchResultDto>> Handle(
        SearchQuery query,
        CancellationToken ct)
    {
        var embedding = await _embeddingService.GenerateEmbeddingAsync(query.Query, ct);
        var results = await _vectorStore.SearchAsync(embedding, query.TopK, ct);

        return results.Select(r => new SearchResultDto(
            r.DocumentId,
            r.DocumentName,
            r.ChunkIndex,
            r.PageNumber,
            r.StartChar,
            r.EndChar,
            r.Score,
            r.Text,
            r.BlockKind,
            r.Section
        )).ToList();
    }
}
