using Vistex.Domain.Common;

namespace Vistex.Domain.News;

public static class NewsSymbolMatchTypes
{
    public const string Ticker = "Ticker";
    public const string Alias = "Alias";
    public const string Keyword = "Keyword";
}

/// <summary>
/// Links a canonical news article to a tradable symbol extracted from title/summary.
/// </summary>
public sealed class NewsArticleSymbol : Entity
{
    public Guid NewsArticleId { get; private set; }
    public string Symbol { get; private set; } = string.Empty;
    public decimal Confidence { get; private set; }
    public string MatchType { get; private set; } = NewsSymbolMatchTypes.Keyword;

    private NewsArticleSymbol()
    {
    }

    public static NewsArticleSymbol Create(
        Guid newsArticleId,
        string symbol,
        decimal confidence,
        string matchType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(matchType);
        if (newsArticleId == Guid.Empty)
        {
            throw new ArgumentException("News article id is required.", nameof(newsArticleId));
        }

        if (confidence is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(confidence));
        }

        return new NewsArticleSymbol
        {
            NewsArticleId = newsArticleId,
            Symbol = symbol.Trim().ToUpperInvariant(),
            Confidence = confidence,
            MatchType = matchType.Trim()
        };
    }
}
