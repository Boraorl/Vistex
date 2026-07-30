using Vistex.Domain.News;

namespace Vistex.Infrastructure.News;

public sealed record NewsTaxonomyResult(
    string Category,
    decimal CategoryConfidence,
    string Importance,
    decimal ImportanceConfidence,
    string Sentiment,
    decimal SentimentConfidence,
    decimal SourceReliability);

/// <summary>
/// Rule-based category / importance / sentiment for canonical headlines.
/// Confidences are 0–1.
/// </summary>
public static class NewsTaxonomyClassifier
{
    private static readonly string[] MacroKeywords =
    [
        "fed", "fomc", "ecb", "boj", "rate hike", "rate cut", "interest rate", "cpi", "inflation",
        "gdp", "nfp", "payroll", "treasury", "central bank", "recession", "stimulus", "tariff",
        // TR macro (BIST / TRY related coverage)
        "tcmb", "tüfe", "tufe", "enflasyon", "faiz kararı", "faiz karari", "merkez bankası", "merkez bankasi",
        "tüik", "tuik", "bütçe", "butce", "cari açık", "cari acik",
    ];

    private static readonly string[] CryptoKeywords =
    [
        "bitcoin", "ethereum", "crypto", "blockchain", "token", "defi", "nft", "stablecoin", "btc", "eth", "solana",
        "kripto", "bitcoin",
    ];

    private static readonly string[] FxKeywords =
    [
        "forex", "currency", "dollar", "euro", "yen", "sterling", "exchange rate", "usd/", "eur/", "gbp/",
        "dolar", "döviz", "doviz", "kur", "usd/try", "eur/try",
    ];

    private static readonly string[] CommodityKeywords =
    [
        "oil", "crude", "brent", "wti", "gold", "silver", "copper", "wheat", "commodity", "bullion",
        "altın", "altin", "gümüş", "gumus", "petrol", "brent",
    ];

    private static readonly string[] EquityKeywords =
    [
        "stock", "shares", "earnings", "nasdaq", "s&p", "dow", "ipo", "guidance", "revenue", "eps",
        "borsa", "bist", "hisse", "bist 100", "bist100", "getiri", "bilanço", "bilanco", "net kâr", "net kar",
    ];

    private static readonly string[] HighKeywords =
    [
        "fed", "fomc", "ecb", "rate decision", "emergency", "crash", "bailout", "default", "war", "cpi", "nfp",
        "tcmb", "faiz kararı", "faiz karari", "enflasyon", "tüfe",
    ];

    private static readonly string[] LowKeywords =
    [
        "opens store", "new store", "appoints", "names", "partnership buzz", "rumor", "celebrity"
    ];

    private static readonly string[] PositiveWords =
    [
        "beat", "beats", "surge", "surges", "rally", "rallies", "soar", "soars", "jump", "jumps",
        "upgrade", "upgrades", "record high", "profit", "growth", "bullish", "gain", "gains"
    ];

    private static readonly string[] NegativeWords =
    [
        "miss", "misses", "plunge", "plunges", "slump", "slumps", "crash", "crashes", "downgrade",
        "loss", "losses", "lawsuit", "bankruptcy", "default", "recession", "bearish", "cut", "cuts"
    ];

    private static readonly Dictionary<string, string> SourceCategoryHint = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CoinDesk"] = NewsCategories.Crypto,
        ["Cointelegraph"] = NewsCategories.Crypto,
        ["Decrypt"] = NewsCategories.Crypto,
        ["The Block"] = NewsCategories.Crypto,
        ["CryptoSlate"] = NewsCategories.Crypto,
        ["Bitcoin Magazine"] = NewsCategories.Crypto,
        ["Benzinga"] = NewsCategories.Equity,
        ["Fortune"] = NewsCategories.Equity,
        ["OilPrice"] = NewsCategories.Commodity,
        ["Anadolu Ajansı Ekonomi"] = NewsCategories.Macro,
        ["Dünya Gazetesi"] = NewsCategories.Equity,
        ["Doviz.com"] = NewsCategories.Fx,
    };

    public static NewsTaxonomyResult Classify(
        string title,
        string? summary,
        string source,
        int sourceCount,
        IReadOnlyList<string> linkedSymbols,
        IReadOnlyList<string>? coveringSources = null)
    {
        var text = $"{title} {summary}".ToLowerInvariant();
        var sources = new List<string> { source };
        if (coveringSources is not null)
        {
            sources.AddRange(coveringSources.Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        var sourceReliability = NewsSourceReliabilityCatalog.MaxFor(sources);
        var (category, categoryConfidence) = ClassifyCategory(text, source, linkedSymbols);
        var (importance, importanceConfidence) = ClassifyImportance(
            text,
            sourceCount,
            category,
            sourceReliability);
        var (sentiment, sentimentConfidence) = ClassifySentiment(text);

        return new NewsTaxonomyResult(
            category,
            categoryConfidence,
            importance,
            importanceConfidence,
            sentiment,
            sentimentConfidence,
            sourceReliability);
    }

    private static (string Category, decimal Confidence) ClassifyCategory(
        string text,
        string source,
        IReadOnlyList<string> linkedSymbols)
    {
        var scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            [NewsCategories.Macro] = CountHits(text, MacroKeywords),
            [NewsCategories.Crypto] = CountHits(text, CryptoKeywords),
            [NewsCategories.Fx] = CountHits(text, FxKeywords),
            [NewsCategories.Commodity] = CountHits(text, CommodityKeywords),
            [NewsCategories.Equity] = CountHits(text, EquityKeywords),
        };

        if (SourceCategoryHint.TryGetValue(source, out var hint))
        {
            scores[hint] = scores.GetValueOrDefault(hint) + 2;
        }

        foreach (var symbol in linkedSymbols)
        {
            var upper = symbol.ToUpperInvariant();
            if (upper is "BTCUSD" or "ETHUSD" or "SOLUSD" or "XRPUSD" or "DOGEUSD" or "ADAUSD" or "AVAXUSD" or "BNBUSD")
            {
                scores[NewsCategories.Crypto] += 3;
            }
            else if (upper is "USDTRY" or "EURTRY" or "GBPTRY" or "EURUSD" or "GBPUSD")
            {
                scores[NewsCategories.Fx] += 3;
            }
            else if (upper is "XAUUSD" or "XAGUSD" or "BRENTUSD" or "WTIUSD" or "GOLD" or "SILVER")
            {
                scores[NewsCategories.Commodity] += 3;
            }
            else if (upper.Length is >= 1 and <= 6 && upper.All(char.IsLetter))
            {
                // US tickers + BIST codes (e.g. THYAO, GARAN).
                scores[NewsCategories.Equity] += 1;
            }
        }

        var ordered = scores.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).ToList();
        var best = ordered[0];
        if (best.Value <= 0)
        {
            return (NewsCategories.Equity, 0.35m);
        }

        var second = ordered.Count > 1 ? ordered[1].Value : 0;
        var confidence = ClampConfidence(best.Value / (decimal)(best.Value + Math.Max(second, 1)));
        return (best.Key, confidence);
    }

    private static (string Importance, decimal Confidence) ClassifyImportance(
        string text,
        int sourceCount,
        string category,
        decimal sourceReliability)
    {
        var highHits = CountHits(text, HighKeywords);
        var lowHits = CountHits(text, LowKeywords);
        var hasEarnings = text.Contains("earnings", StringComparison.Ordinal);

        // coverageScore: 1 source → 0, 4+ sources → 1
        var coverageScore = Math.Clamp((sourceCount - 1) / 3.0m, 0m, 1m);

        var keywordScore = 0m;
        if (highHits > 0)
        {
            keywordScore = Math.Min(1m, 0.55m + (0.15m * highHits));
        }
        else if (hasEarnings)
        {
            keywordScore = 0.55m;
        }

        if (lowHits > 0 && highHits == 0)
        {
            keywordScore = Math.Min(keywordScore, 0.15m);
        }

        var composite =
            (0.35m * coverageScore) +
            (0.35m * sourceReliability) +
            (0.30m * keywordScore);

        if (category == NewsCategories.Macro)
        {
            composite = Math.Min(1m, composite + 0.12m);
        }

        string importance;
        if (composite >= 0.72m || highHits >= 2)
        {
            importance = NewsImportanceLevels.High;
        }
        else if (composite >= 0.45m || sourceCount >= 2 || hasEarnings)
        {
            importance = NewsImportanceLevels.Medium;
        }
        else
        {
            importance = NewsImportanceLevels.Low;
        }

        // Fluff + single weak coverage stays Low even if reliability is decent.
        if (lowHits > 0 && sourceCount <= 1 && highHits == 0)
        {
            importance = NewsImportanceLevels.Low;
            composite = Math.Min(composite, 0.40m);
        }

        var confidence = ClampConfidence(0.40m + (composite * 0.55m));
        return (importance, confidence);
    }

    private static (string Sentiment, decimal Confidence) ClassifySentiment(string text)
    {
        var pos = CountHits(text, PositiveWords);
        var neg = CountHits(text, NegativeWords);
        if (pos == 0 && neg == 0)
        {
            return (NewsSentiments.Neutral, 0.50m);
        }

        var total = pos + neg;
        var margin = Math.Abs(pos - neg) / (decimal)total;
        var confidence = ClampConfidence(0.55m + (margin * 0.40m));

        if (pos > neg)
        {
            return (NewsSentiments.Positive, confidence);
        }

        if (neg > pos)
        {
            return (NewsSentiments.Negative, confidence);
        }

        return (NewsSentiments.Neutral, 0.55m);
    }

    private static int CountHits(string text, IEnumerable<string> keywords)
        => keywords.Count(k => text.Contains(k, StringComparison.Ordinal));

    private static decimal ClampConfidence(decimal value)
        => Math.Round(Math.Clamp(value, 0.05m, 0.99m), 2, MidpointRounding.AwayFromZero);
}
