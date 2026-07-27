using Microsoft.EntityFrameworkCore;
using Vistex.Application.News.Interfaces;
using Vistex.Domain.News;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.News;

public sealed class NewsArticleStore(VistexDbContext dbContext) : INewsArticleStore
{
    public async Task<IReadOnlyList<NewsArticle>> GetRecentCanonicalAsync(
        TimeSpan window,
        CancellationToken cancellationToken = default)
    {
        var since = DateTimeOffset.UtcNow - window;

        return await dbContext.NewsArticles
            .AsNoTracking()
            .Where(a => a.DuplicateOfId == null && a.PublishedAt >= since)
            .OrderByDescending(a => a.PublishedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsByNormalizedUrlAsync(
        string normalizedUrl,
        CancellationToken cancellationToken = default)
        => dbContext.NewsArticles
            .AsNoTracking()
            .AnyAsync(a => a.NormalizedUrl == normalizedUrl, cancellationToken);

    public Task<NewsArticle?> GetTrackedByNormalizedUrlAsync(
        string normalizedUrl,
        CancellationToken cancellationToken = default)
        => dbContext.NewsArticles
            .FirstOrDefaultAsync(a => a.NormalizedUrl == normalizedUrl, cancellationToken);

    public async Task AddRangeAsync(
        IReadOnlyList<NewsArticle> articles,
        CancellationToken cancellationToken = default)
    {
        dbContext.NewsArticles.AddRange(articles);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<NewsArticle?> GetTrackedByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => dbContext.NewsArticles.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => dbContext.SaveChangesAsync(cancellationToken);
}
