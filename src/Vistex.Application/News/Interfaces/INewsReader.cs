using Vistex.Application.News.Dtos;

namespace Vistex.Application.News.Interfaces;

public interface INewsReader
{
    Task<IReadOnlyList<NewsArticleDto>> GetLatestAsync(
        int take = 50,
        string? symbol = null,
        string? category = null,
        string? importance = null,
        string? sentiment = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NewsArticleDto>> GetHeadlinesAsync(
        int take = 5,
        CancellationToken cancellationToken = default);

    Task<NewsArticleDetailDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NewsArticleDto>> GetBySymbolsAsync(
        IReadOnlyList<string> symbols,
        int take = 20,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NewsImpactDto>> GetImpactAsync(
        int hours = 24,
        int take = 10,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NewsProviderHealthDto>> GetProviderHealthAsync(
        CancellationToken cancellationToken = default);
}
