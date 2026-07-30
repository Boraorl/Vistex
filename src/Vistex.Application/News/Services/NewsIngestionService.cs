using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.News.Deduplication;
using Vistex.Application.News.Dtos;
using Vistex.Application.News.Filtering;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;
using Vistex.Application.News.Options;
using Vistex.Domain.News;

namespace Vistex.Application.News.Services;

public sealed class NewsIngestionService(
    IEnumerable<INewsSourceProvider> providers,
    INewsArticleStore store,
    INewsUpdateNotifier newsNotifier,
    INewsSymbolEnrichmentService symbolEnrichment,
    IOptions<NewsOptions> options,
    ILogger<NewsIngestionService> logger) : INewsIngestionService
{
    public async Task<NewsIngestionResult> IngestAsync(CancellationToken cancellationToken = default)
    {
        var providerErrors = new List<string>();
        var rawItems = new List<RawNewsItem>();

        foreach (var provider in providers)
        {
            try
            {
                var items = await provider.FetchAsync(cancellationToken);
                rawItems.AddRange(items);
                logger.LogInformation(
                    "News provider {Provider} returned {Count} items",
                    provider.Name,
                    items.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                providerErrors.Add($"{provider.Name}: {ex.Message}");
                logger.LogError(ex, "News provider {Provider} failed", provider.Name);
            }
        }

        var window = TimeSpan.FromHours(Math.Max(1, options.Value.DuplicateWindowHours));
        var canonicalArticles = (await store.GetRecentCanonicalAsync(window, cancellationToken)).ToList();

        var toInsert = new List<NewsArticle>();
        var seenNormalizedUrls = new HashSet<string>(StringComparer.Ordinal);
        var duplicatesDetected = 0;
        var skippedOffTopic = 0;
        var fetchedAt = DateTimeOffset.UtcNow;

        foreach (var item in rawItems)
        {
            if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Url))
            {
                continue;
            }

            if (!TurkishFinanceNewsFilter.ShouldIngest(item.Source, item.Title, item.Summary))
            {
                skippedOffTopic++;
                continue;
            }

            var normalizedUrl = UrlNormalizer.Normalize(item.Url);

            if (!seenNormalizedUrls.Add(normalizedUrl))
            {
                continue;
            }

            if (await store.ExistsByNormalizedUrlAsync(normalizedUrl, cancellationToken))
            {
                // Older rows were ingested before RSS image extraction — fill gaps on re-see.
                if (!string.IsNullOrWhiteSpace(item.ImageUrl))
                {
                    var existing = await store.GetTrackedByNormalizedUrlAsync(normalizedUrl, cancellationToken);
                    if (existing is not null && existing.TrySetImageUrl(item.ImageUrl))
                    {
                        await store.SaveChangesAsync(cancellationToken);
                    }
                }

                continue;
            }

            var duplicateOf = FindDuplicate(item.Title, canonicalArticles, options.Value.DuplicateTitleThreshold);

            var article = NewsArticle.Create(
                item.Title,
                item.Url,
                normalizedUrl,
                item.Source,
                item.PublishedAt,
                fetchedAt,
                duplicateOf?.Id,
                item.Summary,
                item.ImageUrl);

            toInsert.Add(article);

            if (duplicateOf is null)
            {
                canonicalArticles.Add(article);
            }
            else
            {
                duplicatesDetected++;
            }
        }

        if (skippedOffTopic > 0)
        {
            logger.LogInformation(
                "Skipped {Count} off-topic TR feed items (finance relevance filter)",
                skippedOffTopic);
        }

        if (toInsert.Count > 0)
        {
            await store.AddRangeAsync(toInsert, cancellationToken);

            var canonicalInserted = toInsert
                .Where(a => a.DuplicateOfId is null)
                .ToList();

            if (canonicalInserted.Count > 0)
            {
                await symbolEnrichment.EnrichArticlesAsync(
                    canonicalInserted.Select(a => a.Id).ToList(),
                    cancellationToken);

                await newsNotifier.NotifyNewsUpdatedAsync(
                    canonicalInserted
                        .Select(a => new NewsArticleDto(
                            a.Id,
                            a.Title,
                            a.Url,
                            a.Source,
                            a.PublishedAt,
                            a.Summary,
                            a.ImageUrl,
                            Category: a.Category,
                            Importance: a.Importance,
                            Sentiment: a.Sentiment,
                            CategoryConfidence: a.CategoryConfidence,
                            ImportanceConfidence: a.ImportanceConfidence,
                            SentimentConfidence: a.SentimentConfidence,
                            SourceReliability: a.SourceReliability))
                        .ToList(),
                    cancellationToken);
            }
            else if (duplicatesDetected > 0)
            {
                // Multi-source coverage changed — nudge clients to refresh headlines.
                await newsNotifier.NotifyNewsUpdatedAsync([], cancellationToken);
            }
        }

        var reconciled = await ReconcileRecentDuplicatesAsync(
            window,
            options.Value.DuplicateTitleThreshold,
            cancellationToken);
        if (reconciled > 0)
        {
            duplicatesDetected += reconciled;
            logger.LogInformation("Reconciled {Count} near-duplicate headlines into coverage links", reconciled);
            await newsNotifier.NotifyNewsUpdatedAsync([], cancellationToken);
        }

        return new NewsIngestionResult(toInsert.Count, duplicatesDetected, providerErrors);
    }

    /// <summary>
    /// Second pass: link already-persisted canonicals that look like the same story
    /// (catches near-misses from earlier cycles after similarity improvements).
    /// Older article stays canonical; newer becomes the duplicate evidence row.
    /// </summary>
    private async Task<int> ReconcileRecentDuplicatesAsync(
        TimeSpan window,
        double threshold,
        CancellationToken cancellationToken)
    {
        var canonicals = (await store.GetRecentCanonicalAsync(window, cancellationToken))
            .OrderBy(a => a.PublishedAt)
            .ThenBy(a => a.FetchedAt)
            .ToList();

        if (canonicals.Count < 2)
        {
            return 0;
        }

        var linked = new HashSet<Guid>();
        var reconciled = 0;

        for (var i = 0; i < canonicals.Count; i++)
        {
            var older = canonicals[i];
            if (linked.Contains(older.Id))
            {
                continue;
            }

            for (var j = i + 1; j < canonicals.Count; j++)
            {
                var newer = canonicals[j];
                if (linked.Contains(newer.Id))
                {
                    continue;
                }

                // Same publisher + near-identical title is usually a URL variant, still collapse.
                var score = TitleSimilarity.Compute(older.Title, newer.Title);
                if (score < threshold)
                {
                    continue;
                }

                var tracked = await store.GetTrackedByIdAsync(newer.Id, cancellationToken);
                if (tracked is null || !tracked.MarkAsDuplicateOf(older.Id))
                {
                    continue;
                }

                linked.Add(newer.Id);
                reconciled++;
            }
        }

        if (reconciled > 0)
        {
            await store.SaveChangesAsync(cancellationToken);
        }

        return reconciled;
    }

    private static NewsArticle? FindDuplicate(
        string title,
        IReadOnlyList<NewsArticle> canonicalArticles,
        double threshold)
    {
        NewsArticle? best = null;
        var bestScore = 0.0;

        foreach (var candidate in canonicalArticles)
        {
            var score = TitleSimilarity.Compute(title, candidate.Title);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return bestScore >= threshold ? best : null;
    }
}
