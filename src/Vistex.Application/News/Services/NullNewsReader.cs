using Vistex.Application.News.Dtos;
using Vistex.Application.News.Interfaces;

namespace Vistex.Application.News.Services;

public sealed class NullNewsReader : INewsReader
{
    public Task<IReadOnlyList<NewsArticleDto>> GetLatestAsync(
        int take = 50,
        string? symbol = null,
        string? category = null,
        string? importance = null,
        string? sentiment = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NewsArticleDto>>([]);

    public Task<IReadOnlyList<NewsArticleDto>> GetHeadlinesAsync(
        int take = 5,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NewsArticleDto>>([]);

    public Task<NewsArticleDetailDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => Task.FromResult<NewsArticleDetailDto?>(null);

    public Task<IReadOnlyList<NewsArticleDto>> GetBySymbolsAsync(
        IReadOnlyList<string> symbols,
        int take = 20,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NewsArticleDto>>([]);

    public Task<IReadOnlyList<NewsImpactDto>> GetImpactAsync(
        int hours = 24,
        int take = 10,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NewsImpactDto>>([]);

    public Task<IReadOnlyList<NewsProviderHealthDto>> GetProviderHealthAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NewsProviderHealthDto>>([]);
}
