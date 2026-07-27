using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vistex.Application.News.Interfaces;
using Vistex.Domain.News;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.News;

public sealed class NewsSymbolEnrichmentService(
    VistexDbContext dbContext,
    INewsSymbolExtractor extractor,
    ILogger<NewsSymbolEnrichmentService> logger) : INewsSymbolEnrichmentService
{
    public async Task EnrichArticlesAsync(
        IReadOnlyList<Guid> articleIds,
        CancellationToken cancellationToken = default)
    {
        if (articleIds.Count == 0)
        {
            return;
        }

        var articles = await dbContext.NewsArticles
            .Where(a => articleIds.Contains(a.Id) && a.DuplicateOfId == null)
            .ToListAsync(cancellationToken);

        if (articles.Count == 0)
        {
            return;
        }

        await ReplaceSymbolsAndTaxonomyAsync(articles, cancellationToken);
    }

    public async Task EnrichPendingAsync(
        int take = 80,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(take, 1, 200);

        // Prefer never-enriched taxonomy, missing confidence/reliability, then missing symbols, then refresh newest.
        var pending = await dbContext.NewsArticles
            .AsNoTracking()
            .Where(a => a.DuplicateOfId == null)
            .Where(a => a.EnrichmentAt == null
                        || a.CategoryConfidence == null
                        || a.SourceReliability == null
                        || !dbContext.NewsArticleSymbols.Any(s => s.NewsArticleId == a.Id))
            .OrderByDescending(a => a.PublishedAt)
            .Take(limit)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        if (pending.Count < limit)
        {
            var refresh = await dbContext.NewsArticles
                .AsNoTracking()
                .Where(a => a.DuplicateOfId == null)
                .OrderByDescending(a => a.PublishedAt)
                .Take(limit - pending.Count)
                .Select(a => a.Id)
                .ToListAsync(cancellationToken);
            pending = pending.Concat(refresh).Distinct().ToList();
        }

        if (pending.Count == 0)
        {
            return;
        }

        logger.LogInformation("News enrichment for {Count} articles", pending.Count);
        await EnrichArticlesAsync(pending, cancellationToken);
    }

    private async Task ReplaceSymbolsAndTaxonomyAsync(
        IReadOnlyList<NewsArticle> articles,
        CancellationToken cancellationToken)
    {
        var ids = articles.Select(a => a.Id).ToList();
        var existing = await dbContext.NewsArticleSymbols
            .Where(s => ids.Contains(s.NewsArticleId))
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            dbContext.NewsArticleSymbols.RemoveRange(existing);
        }

        var coverageRows = await dbContext.NewsArticles
            .AsNoTracking()
            .Where(d => d.DuplicateOfId != null && ids.Contains(d.DuplicateOfId.Value))
            .Select(d => new { CanonicalId = d.DuplicateOfId!.Value, d.Source })
            .ToListAsync(cancellationToken);

        var coverageSources = coverageRows
            .GroupBy(x => x.CanonicalId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(x => x.Source).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

        var toAdd = new List<NewsArticleSymbol>();
        foreach (var article in articles)
        {
            var hits = await extractor.ExtractAsync(article.Title, article.Summary, cancellationToken);
            foreach (var hit in hits)
            {
                toAdd.Add(NewsArticleSymbol.Create(
                    article.Id,
                    hit.Symbol,
                    hit.Confidence,
                    hit.MatchType));
            }

            var linkedSymbols = hits.Select(h => h.Symbol).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var covering = coverageSources.GetValueOrDefault(article.Id) ?? [];
            var sourceCount = 1 + covering.Count;
            var taxonomy = NewsTaxonomyClassifier.Classify(
                article.Title,
                article.Summary,
                article.Source,
                sourceCount,
                linkedSymbols,
                covering);
            article.SetEnrichment(
                taxonomy.Category,
                taxonomy.CategoryConfidence,
                taxonomy.Importance,
                taxonomy.ImportanceConfidence,
                taxonomy.Sentiment,
                taxonomy.SentimentConfidence,
                taxonomy.SourceReliability);
        }

        if (toAdd.Count > 0)
        {
            dbContext.NewsArticleSymbols.AddRange(toAdd);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogDebug(
            "Enriched {ArticleCount} articles with {LinkCount} symbol links",
            articles.Count,
            toAdd.Count);
    }
}
