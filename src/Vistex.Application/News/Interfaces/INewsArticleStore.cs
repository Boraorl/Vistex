using Vistex.Domain.News;

namespace Vistex.Application.News.Interfaces;

public interface INewsArticleStore
{
    /// <summary>Canonical (non-duplicate) articles published within the window, newest first.</summary>
    Task<IReadOnlyList<NewsArticle>> GetRecentCanonicalAsync(
        TimeSpan window,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNormalizedUrlAsync(
        string normalizedUrl,
        CancellationToken cancellationToken = default);

    Task<NewsArticle?> GetTrackedByNormalizedUrlAsync(
        string normalizedUrl,
        CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IReadOnlyList<NewsArticle> articles,
        CancellationToken cancellationToken = default);

    Task<NewsArticle?> GetTrackedByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
