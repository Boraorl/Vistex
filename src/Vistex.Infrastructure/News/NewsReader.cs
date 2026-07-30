using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vistex.Application.News.Dtos;
using Vistex.Application.News.Filtering;
using Vistex.Application.News.Interfaces;
using Vistex.Domain.News;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.News;

public sealed class NewsReader(
    VistexDbContext dbContext,
    INewsArticleStore store,
    IArticleContentFetcher contentFetcher,
    INewsProviderHealthStore providerHealthStore,
    ILogger<NewsReader> logger) : INewsReader
{
    public async Task<IReadOnlyList<NewsArticleDto>> GetLatestAsync(
        int take = 50,
        string? symbol = null,
        string? category = null,
        string? importance = null,
        string? sentiment = null,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(take, 1, 200);
        var normalizedSymbol = NormalizeFilter(symbol)?.ToUpperInvariant();
        var normalizedCategory = NormalizeFilter(category);
        var normalizedImportance = NormalizeFilter(importance);
        var normalizedSentiment = NormalizeFilter(sentiment);

        IQueryable<NewsArticle> query = dbContext.NewsArticles
            .AsNoTracking()
            .Where(a => a.DuplicateOfId == null);

        if (normalizedSymbol is not null)
        {
            query = query.Where(a => dbContext.NewsArticleSymbols.Any(s =>
                s.NewsArticleId == a.Id && s.Symbol == normalizedSymbol));
        }

        if (normalizedCategory is not null)
        {
            query = query.Where(a => a.Category == normalizedCategory);
        }

        if (normalizedImportance is not null)
        {
            query = query.Where(a => a.Importance == normalizedImportance);
        }

        if (normalizedSentiment is not null)
        {
            query = query.Where(a => a.Sentiment == normalizedSentiment);
        }

        var poolSize = normalizedSymbol is null
            && normalizedCategory is null
            && normalizedImportance is null
            && normalizedSentiment is null
            ? limit * 3
            : limit;

        var articles = await query
            .OrderByDescending(a => a.PublishedAt)
            .Take(poolSize)
            .ToListAsync(cancellationToken);

        var selected = articles
            .Where(a => !NewsPublisherPolicy.IsHiddenFromFeed(a.Source))
            .Where(a => NewsPublisherPolicy.IsListableUrl(a.Url))
            .Where(a => TurkishFinanceNewsFilter.ShouldIngest(a.Source, a.Title, a.Summary))
            .Take(limit)
            .ToList();

        return await MapWithCoverageAsync(selected, cancellationToken);
    }

    public async Task<IReadOnlyList<NewsArticleDto>> GetHeadlinesAsync(
        int take = 5,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(take, 1, 10);
        var poolSize = Math.Clamp(limit * 4, limit, 40);

        // Canonical stories that at least one other source also covered (duplicate link).
        // Prefer High importance, then rows that already have a hero image.
        var pool = await dbContext.NewsArticles
            .AsNoTracking()
            .Where(a => a.DuplicateOfId == null)
            .Where(a => a.Source != "Investing.com")
            .Where(a => dbContext.NewsArticles.Any(d => d.DuplicateOfId == a.Id))
            .OrderByDescending(a => a.Importance == NewsImportanceLevels.High)
            .ThenByDescending(a => a.ImageUrl != null)
            .ThenByDescending(a => a.PublishedAt)
            .Take(poolSize)
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.Url,
                a.Source,
                a.PublishedAt,
                a.Summary,
                a.ImageUrl,
                a.Category,
                a.Importance,
                a.Sentiment
            })
            .ToListAsync(cancellationToken);

        pool = pool
            .Where(a => NewsPublisherPolicy.IsListableUrl(a.Url))
            .Where(a => TurkishFinanceNewsFilter.ShouldIngest(a.Source, a.Title, a.Summary))
            .ToList();

        var selected = new List<(
            Guid Id,
            string Title,
            string Url,
            string Source,
            DateTimeOffset PublishedAt,
            string? Summary,
            string? ImageUrl,
            string? Category,
            string? Importance,
            string? Sentiment)>();

        foreach (var a in pool.Where(x => !string.IsNullOrWhiteSpace(NewsImageRules.Sanitize(x.ImageUrl))))
        {
            selected.Add((a.Id, a.Title, a.Url, a.Source, a.PublishedAt, a.Summary, NewsImageRules.Sanitize(a.ImageUrl), a.Category, a.Importance, a.Sentiment));
            if (selected.Count >= limit)
            {
                break;
            }
        }

        if (selected.Count < limit)
        {
            foreach (var a in pool.Where(x => string.IsNullOrWhiteSpace(NewsImageRules.Sanitize(x.ImageUrl))))
            {
                if (selected.Count >= limit)
                {
                    break;
                }

                var imageUrl = await TryBackfillImageAsync(a.Id, a.Url, cancellationToken);
                if (string.IsNullOrWhiteSpace(imageUrl))
                {
                    continue;
                }

                selected.Add((a.Id, a.Title, a.Url, a.Source, a.PublishedAt, a.Summary, imageUrl, a.Category, a.Importance, a.Sentiment));
            }
        }

        if (selected.Count < Math.Min(3, limit))
        {
            var selectedIds = selected.Select(s => s.Id).ToHashSet();
            foreach (var a in pool)
            {
                if (selected.Count >= limit)
                {
                    break;
                }

                if (!selectedIds.Add(a.Id))
                {
                    continue;
                }

                selected.Add((a.Id, a.Title, a.Url, a.Source, a.PublishedAt, a.Summary, NewsImageRules.Sanitize(a.ImageUrl), a.Category, a.Importance, a.Sentiment));
            }
        }

        var coverage = await LoadDuplicateRefsAsync(
            selected.Select(s => s.Id).ToList(),
            cancellationToken);

        var idList = selected.Select(s => s.Id).ToList();
        var entities = await dbContext.NewsArticles
            .AsNoTracking()
            .Where(a => idList.Contains(a.Id))
            .ToListAsync(cancellationToken);
        var entityById = entities.ToDictionary(a => a.Id);
        var imageById = selected.ToDictionary(s => s.Id, s => s.ImageUrl);
        var symbolsById = await LoadSymbolsAsync(idList, cancellationToken);

        return selected
            .OrderByDescending(a => a.PublishedAt)
            .Select(a =>
            {
                var entity = entityById[a.Id];
                var dups = coverage.GetValueOrDefault(a.Id) ?? [];
                var (sourceCount, alsoReportedBy) = NewsCoverageBuilder.Build(a.Source, dups);
                var symbols = symbolsById.GetValueOrDefault(a.Id);
                return new NewsArticleDto(
                    entity.Id,
                    entity.Title,
                    entity.Url,
                    entity.Source,
                    entity.PublishedAt,
                    entity.Summary,
                    imageById.GetValueOrDefault(a.Id) ?? NewsImageRules.Sanitize(entity.ImageUrl),
                    sourceCount,
                    alsoReportedBy,
                    entity.Category,
                    entity.Importance,
                    entity.Sentiment,
                    entity.CategoryConfidence,
                    entity.ImportanceConfidence,
                    entity.SentimentConfidence,
                    entity.SourceReliability,
                    symbols);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<NewsArticleDto>> GetBySymbolsAsync(
        IReadOnlyList<string> symbols,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(take, 1, 100);
        var normalized = symbols
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();

        if (normalized.Count == 0)
        {
            return [];
        }

        var selected = await dbContext.NewsArticles
            .AsNoTracking()
            .Where(a => a.DuplicateOfId == null)
            .Where(a => dbContext.NewsArticleSymbols.Any(s =>
                s.NewsArticleId == a.Id && normalized.Contains(s.Symbol)))
            .OrderByDescending(a => a.PublishedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        selected = selected
            .Where(a => !NewsPublisherPolicy.IsHiddenFromFeed(a.Source))
            .Where(a => NewsPublisherPolicy.IsListableUrl(a.Url))
            .ToList();

        return await MapWithCoverageAsync(selected, cancellationToken);
    }

    public async Task<IReadOnlyList<NewsImpactDto>> GetImpactAsync(
        int hours = 24,
        int take = 10,
        CancellationToken cancellationToken = default)
    {
        var windowHours = Math.Clamp(hours, 1, 168);
        var limit = Math.Clamp(take, 1, 50);
        var since = DateTimeOffset.UtcNow.AddHours(-windowHours);

        var rows = await (
            from s in dbContext.NewsArticleSymbols.AsNoTracking()
            join a in dbContext.NewsArticles.AsNoTracking() on s.NewsArticleId equals a.Id
            where a.DuplicateOfId == null && a.PublishedAt >= since
            select new { s.Symbol, s.NewsArticleId }
        ).ToListAsync(cancellationToken);

        return rows
            .GroupBy(x => x.Symbol)
            .Select(g => new NewsImpactDto(g.Key, g.Select(x => x.NewsArticleId).Distinct().Count()))
            .OrderByDescending(x => x.ArticleCount)
            .ThenBy(x => x.Symbol)
            .Take(limit)
            .ToList();
    }

    public Task<IReadOnlyList<NewsProviderHealthDto>> GetProviderHealthAsync(
        CancellationToken cancellationToken = default)
        => providerHealthStore.GetAllAsync(cancellationToken);

    private async Task<IReadOnlyList<NewsArticleDto>> MapWithCoverageAsync(
        IReadOnlyList<NewsArticle> selected,
        CancellationToken cancellationToken)
    {
        var coverage = await LoadDuplicateRefsAsync(
            selected.Select(a => a.Id).ToList(),
            cancellationToken);
        var symbolsById = await LoadSymbolsAsync(
            selected.Select(a => a.Id).ToList(),
            cancellationToken);

        return selected
            .Select(a =>
            {
                var dups = coverage.GetValueOrDefault(a.Id) ?? [];
                var (sourceCount, alsoReportedBy) = NewsCoverageBuilder.Build(a.Source, dups);
                return new NewsArticleDto(
                    a.Id,
                    a.Title,
                    a.Url,
                    a.Source,
                    a.PublishedAt,
                    a.Summary,
                    NewsImageRules.Sanitize(a.ImageUrl),
                    sourceCount,
                    alsoReportedBy,
                    a.Category,
                    a.Importance,
                    a.Sentiment,
                    a.CategoryConfidence,
                    a.ImportanceConfidence,
                    a.SentimentConfidence,
                    a.SourceReliability,
                    symbolsById.GetValueOrDefault(a.Id));
            })
            .ToList();
    }

    public async Task<NewsArticleDetailDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var article = await store.GetTrackedByIdAsync(id, cancellationToken);
        if (article is null || article.DuplicateOfId is not null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(article.ContentHtml) && article.ContentFetchedAt is null)
        {
            try
            {
                if (NewsPublisherPolicy.ShouldSkipFullTextFetch(article.Url))
                {
                    article.MarkContentFetchAttempted();
                    await store.SaveChangesAsync(cancellationToken);
                }
                else
                {
                    var fetched = await contentFetcher.FetchAsync(article.Url, cancellationToken);
                    if (fetched is not null &&
                        (!string.IsNullOrWhiteSpace(fetched.ContentHtml)
                         || !string.IsNullOrWhiteSpace(fetched.Summary)
                         || !string.IsNullOrWhiteSpace(fetched.ImageUrl)))
                    {
                        var imageUrl = NewsImageRules.Sanitize(fetched.ImageUrl);
                        article.SetContent(fetched.ContentHtml, imageUrl, fetched.Summary);
                    }
                    else
                    {
                        article.MarkContentFetchAttempted();
                    }

                    await store.SaveChangesAsync(cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Failed to extract content for news article {Id}", id);
                try
                {
                    article.MarkContentFetchAttempted();
                    await store.SaveChangesAsync(cancellationToken);
                }
                catch (Exception saveEx) when (saveEx is not OperationCanceledException)
                {
                    logger.LogWarning(saveEx, "Failed to persist content-fetch marker for {Id}", id);
                }
            }
        }

        if (NewsImageRules.IsUnusable(article.ImageUrl) && article.ClearImageUrl())
        {
            await store.SaveChangesAsync(cancellationToken);
        }

        var coverage = await LoadDuplicateRefsAsync([article.Id], cancellationToken);
        var dups = coverage.GetValueOrDefault(article.Id) ?? [];
        var (sourceCount, alsoReportedBy) = NewsCoverageBuilder.Build(article.Source, dups);
        var symbolsById = await LoadSymbolsAsync([article.Id], cancellationToken);

        return new NewsArticleDetailDto(
            article.Id,
            article.Title,
            article.Url,
            article.Source,
            article.PublishedAt,
            article.Summary,
            article.ContentHtml,
            NewsImageRules.Sanitize(article.ImageUrl),
            sourceCount,
            alsoReportedBy,
            article.Category,
            article.Importance,
            article.Sentiment,
            article.CategoryConfidence,
            article.ImportanceConfidence,
            article.SentimentConfidence,
            article.SourceReliability,
            symbolsById.GetValueOrDefault(article.Id));
    }

    private async Task<Dictionary<Guid, IReadOnlyList<string>>> LoadSymbolsAsync(
        IReadOnlyList<Guid> articleIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, IReadOnlyList<string>>();
        if (articleIds.Count == 0)
        {
            return result;
        }

        var rows = await dbContext.NewsArticleSymbols
            .AsNoTracking()
            .Where(s => articleIds.Contains(s.NewsArticleId))
            .Select(s => new { s.NewsArticleId, s.Symbol })
            .ToListAsync(cancellationToken);

        foreach (var group in rows.GroupBy(r => r.NewsArticleId))
        {
            result[group.Key] = group
                .Select(r => r.Symbol)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return result;
    }

    private async Task<Dictionary<Guid, List<(string Source, string Url, DateTimeOffset PublishedAt)>>> LoadDuplicateRefsAsync(
        IReadOnlyList<Guid> canonicalIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, List<(string, string, DateTimeOffset)>>();
        if (canonicalIds.Count == 0)
        {
            return result;
        }

        var duplicates = await dbContext.NewsArticles
            .AsNoTracking()
            .Where(d => d.DuplicateOfId != null && canonicalIds.Contains(d.DuplicateOfId.Value))
            .Select(d => new
            {
                CanonicalId = d.DuplicateOfId!.Value,
                d.Source,
                d.Url,
                d.PublishedAt
            })
            .ToListAsync(cancellationToken);

        foreach (var group in duplicates.GroupBy(d => d.CanonicalId))
        {
            result[group.Key] = group
                .Select(d => (d.Source, d.Url, d.PublishedAt))
                .ToList();
        }

        return result;
    }

    private async Task<string?> TryBackfillImageAsync(
        Guid id,
        string url,
        CancellationToken cancellationToken)
    {
        try
        {
            var article = await store.GetTrackedByIdAsync(id, cancellationToken);
            if (article is null)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(NewsImageRules.Sanitize(article.ImageUrl)))
            {
                return article.ImageUrl;
            }

            if (NewsImageRules.IsUnusable(article.ImageUrl))
            {
                article.ClearImageUrl();
            }

            var fetched = await contentFetcher.FetchAsync(url, cancellationToken);
            if (fetched is null || string.IsNullOrWhiteSpace(NewsImageRules.Sanitize(fetched.ImageUrl)))
            {
                return null;
            }

            article.SetContent(fetched.ContentHtml, NewsImageRules.Sanitize(fetched.ImageUrl), fetched.Summary);
            await store.SaveChangesAsync(cancellationToken);
            return article.ImageUrl;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to backfill image for news article {Id}", id);
            return null;
        }
    }

    private static string? NormalizeFilter(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
