using Vistex.Application.News.Dtos;

namespace Vistex.Application.News.Interfaces;

public interface INewsService
{
    Task<IReadOnlyList<NewsArticleDto>> GetLatestAsync(
        int take = 50,
        string? symbol = null,
        string? category = null,
        string? importance = null,
        string? sentiment = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Top stories covered by 2+ sources (canonical with at least one duplicate link).
    /// Newest first; capped at <paramref name="take"/> (home carousel uses 5).
    /// </summary>
    Task<IReadOnlyList<NewsArticleDto>> GetHeadlinesAsync(
        int take = 5,
        CancellationToken cancellationToken = default);

    Task<NewsArticleDetailDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Canonical articles linked to any of the given symbols (portfolio / multi-asset).
    /// </summary>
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
