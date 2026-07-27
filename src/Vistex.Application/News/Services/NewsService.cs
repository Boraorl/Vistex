using Vistex.Application.News.Dtos;
using Vistex.Application.News.Interfaces;

namespace Vistex.Application.News.Services;

public sealed class NewsService(INewsReader reader) : INewsService
{
    public Task<IReadOnlyList<NewsArticleDto>> GetLatestAsync(
        int take = 50,
        string? symbol = null,
        string? category = null,
        string? importance = null,
        string? sentiment = null,
        CancellationToken cancellationToken = default)
        => reader.GetLatestAsync(take, symbol, category, importance, sentiment, cancellationToken);

    public Task<IReadOnlyList<NewsArticleDto>> GetHeadlinesAsync(
        int take = 5,
        CancellationToken cancellationToken = default)
        => reader.GetHeadlinesAsync(take, cancellationToken);

    public Task<NewsArticleDetailDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => reader.GetByIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<NewsArticleDto>> GetBySymbolsAsync(
        IReadOnlyList<string> symbols,
        int take = 20,
        CancellationToken cancellationToken = default)
        => reader.GetBySymbolsAsync(symbols, take, cancellationToken);

    public Task<IReadOnlyList<NewsImpactDto>> GetImpactAsync(
        int hours = 24,
        int take = 10,
        CancellationToken cancellationToken = default)
        => reader.GetImpactAsync(hours, take, cancellationToken);

    public Task<IReadOnlyList<NewsProviderHealthDto>> GetProviderHealthAsync(
        CancellationToken cancellationToken = default)
        => reader.GetProviderHealthAsync(cancellationToken);
}
