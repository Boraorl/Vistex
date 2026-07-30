using Vistex.Domain.Common;

namespace Vistex.Domain.News;

public sealed class NewsArticle : Entity
{
    public string Title { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public string NormalizedUrl { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public DateTimeOffset PublishedAt { get; private set; }
    public DateTimeOffset FetchedAt { get; private set; }
    public string? Summary { get; private set; }
    public string? ContentHtml { get; private set; }
    public string? ImageUrl { get; private set; }
    public DateTimeOffset? ContentFetchedAt { get; private set; }

    /// <summary>Macro | Equity | Crypto | FX | Commodity — set on canonical rows only.</summary>
    public string? Category { get; private set; }

    /// <summary>0–1 confidence for <see cref="Category"/>.</summary>
    public decimal? CategoryConfidence { get; private set; }

    /// <summary>High | Medium | Low — event-level importance.</summary>
    public string? Importance { get; private set; }

    /// <summary>0–1 confidence for <see cref="Importance"/>.</summary>
    public decimal? ImportanceConfidence { get; private set; }

    /// <summary>Positive | Negative | Neutral — rule-based sentiment.</summary>
    public string? Sentiment { get; private set; }

    /// <summary>0–1 confidence for <see cref="Sentiment"/>.</summary>
    public decimal? SentimentConfidence { get; private set; }

    /// <summary>
    /// Max publisher reliability (0–1) across canonical + also-reported sources at enrichment time.
    /// </summary>
    public decimal? SourceReliability { get; private set; }

    public DateTimeOffset? EnrichmentAt { get; private set; }

    /// <summary>
    /// Null when this article is the canonical (first-seen) story.
    /// Set when a later article from another source is judged to cover
    /// the same story, so the feed can dedupe without discarding evidence.
    /// </summary>
    public Guid? DuplicateOfId { get; private set; }

    private NewsArticle()
    {
    }

    public static NewsArticle Create(
        string title,
        string url,
        string normalizedUrl,
        string source,
        DateTimeOffset publishedAt,
        DateTimeOffset fetchedAt,
        Guid? duplicateOfId = null,
        string? summary = null,
        string? imageUrl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return new NewsArticle
        {
            Title = title.Trim(),
            Url = url.Trim(),
            NormalizedUrl = normalizedUrl.Trim(),
            Source = source.Trim(),
            PublishedAt = publishedAt,
            FetchedAt = fetchedAt,
            DuplicateOfId = duplicateOfId,
            Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim(),
            ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim()
        };
    }

    public void SetContent(string? contentHtml, string? imageUrl, string? summary = null)
    {
        ContentHtml = string.IsNullOrWhiteSpace(contentHtml) ? ContentHtml : contentHtml.Trim();
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? ImageUrl : imageUrl.Trim();
        if (!string.IsNullOrWhiteSpace(summary))
        {
            Summary = summary.Trim();
        }

        ContentFetchedAt = DateTimeOffset.UtcNow;
        Touch();
    }

    /// <summary>
    /// Records that we already tried to scrape the publisher page (including
    /// soft failures like 403/401) so detail views do not keep re-hitting blocked hosts.
    /// </summary>
    public void MarkContentFetchAttempted()
    {
        ContentFetchedAt = DateTimeOffset.UtcNow;
        Touch();
    }

    /// <summary>
    /// Fills ImageUrl when missing, or upgrades a known tiny thumb to a larger URL from RSS.
    /// </summary>
    public bool TrySetImageUrl(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return false;
        }

        var next = imageUrl.Trim();
        if (string.IsNullOrWhiteSpace(ImageUrl))
        {
            ImageUrl = next;
            Touch();
            return true;
        }

        var currentIsTiny = ImageUrl.Contains("/Cw160h90", StringComparison.OrdinalIgnoreCase)
            || ImageUrl.Contains("_108x81", StringComparison.OrdinalIgnoreCase);
        var nextIsTiny = next.Contains("/Cw160h90", StringComparison.OrdinalIgnoreCase)
            || next.Contains("_108x81", StringComparison.OrdinalIgnoreCase);

        if (currentIsTiny && !nextIsTiny && !string.Equals(ImageUrl, next, StringComparison.Ordinal))
        {
            ImageUrl = next;
            Touch();
            return true;
        }

        return false;
    }

    public bool ClearImageUrl()
    {
        if (string.IsNullOrWhiteSpace(ImageUrl))
        {
            return false;
        }

        ImageUrl = null;
        Touch();
        return true;
    }

    public void SetEnrichment(
        string category,
        decimal categoryConfidence,
        string importance,
        decimal importanceConfidence,
        string sentiment,
        decimal sentimentConfidence,
        decimal sourceReliability)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(importance);
        ArgumentException.ThrowIfNullOrWhiteSpace(sentiment);

        Category = category.Trim();
        CategoryConfidence = Clamp01(categoryConfidence);
        Importance = importance.Trim();
        ImportanceConfidence = Clamp01(importanceConfidence);
        Sentiment = sentiment.Trim();
        SentimentConfidence = Clamp01(sentimentConfidence);
        SourceReliability = Clamp01(sourceReliability);
        EnrichmentAt = DateTimeOffset.UtcNow;
        Touch();
    }

    /// <summary>
    /// Links this row under an earlier canonical so the feed shows one card with coverage.
    /// Only allowed on currently-canonical articles (no chains).
    /// </summary>
    public bool MarkAsDuplicateOf(Guid canonicalId)
    {
        if (canonicalId == Guid.Empty || canonicalId == Id)
        {
            return false;
        }

        if (DuplicateOfId is not null)
        {
            return false;
        }

        DuplicateOfId = canonicalId;
        Touch();
        return true;
    }

    private static decimal Clamp01(decimal value)
        => Math.Round(Math.Clamp(value, 0m, 1m), 2, MidpointRounding.AwayFromZero);
}
