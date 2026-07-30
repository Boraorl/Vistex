using System.Text.RegularExpressions;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;
using Vistex.Domain.News;

namespace Vistex.Infrastructure.News;

/// <summary>
/// Rule-based headline → symbol matcher. Aliases + ticker variants against a live asset catalog.
/// Matches on word boundaries only — substring hits like "uni" inside "unit" are rejected.
/// </summary>
public sealed class NewsSymbolExtractor(INewsSymbolCatalog catalog) : INewsSymbolExtractor
{
    // Keep letters (incl. Turkish) + digits; strip other punctuation to spaces.
    private static readonly Regex NonWord = new(@"[^\p{L}\p{N}\s./-]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex MultiSpace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Common English words that must never match as a lone alias/token.
    /// </summary>
    private static readonly HashSet<string> AmbiguousTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        // 3-letter
        "uni", "near", "link", "dot", "ton", "apt", "all", "and", "are", "but", "buy", "can",
        "cap", "few", "for", "gas", "has", "low", "new", "not", "now", "off", "oil", "old",
        "one", "out", "pay", "per", "the", "two", "was", "you", "any", "big", "ai",
        // 4+ letter English collisions with tickers / bases
        "flow", "cash", "unit", "stock", "share", "shares", "bank", "bond", "bonds",
        "rate", "rates", "fund", "funds",
        "render", "maker", "token", "chain", "block", "trade", "market", "price",
        "index", "money", "credit", "debit", "swap", "pool", "mint", "burn",
    };

    public async Task<IReadOnlyList<SymbolExtractionHit>> ExtractAsync(
        string title,
        string? summary,
        CancellationToken cancellationToken = default)
    {
        var haystack = Normalize($"{title} {summary}");
        if (string.IsNullOrWhiteSpace(haystack))
        {
            return [];
        }

        var entries = await catalog.GetEntriesAsync(cancellationToken);
        var best = new Dictionary<string, SymbolExtractionHit>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in entries)
        {
            TryMatch(entry, haystack, best);
        }

        return best.Values
            .Where(h => h.Confidence >= 0.65m)
            .OrderByDescending(h => h.Confidence)
            .ThenBy(h => h.Symbol)
            .Take(5)
            .ToList();
    }

    private static void TryMatch(
        SymbolCatalogEntry entry,
        string haystack,
        Dictionary<string, SymbolExtractionHit> best)
    {
        var symbol = entry.Symbol.ToUpperInvariant();

        foreach (var alias in entry.Aliases.OrderByDescending(a => a.Length))
        {
            if (!ContainsPhrase(haystack, alias))
            {
                continue;
            }

            Consider(best, symbol, 0.88m, NewsSymbolMatchTypes.Alias);
            return;
        }

        var ticker = symbol.ToLowerInvariant();
        // Short tickers (NOW, LIN, …) collide with English words — require aliases.
        if (ticker.Length >= 4 && !AmbiguousTokens.Contains(ticker) && ContainsWord(haystack, ticker))
        {
            Consider(best, symbol, 0.95m, NewsSymbolMatchTypes.Ticker);
            return;
        }

        foreach (var variant in SymbolVariants(symbol))
        {
            if (!ContainsPhrase(haystack, variant))
            {
                continue;
            }

            Consider(best, symbol, 0.72m, NewsSymbolMatchTypes.Keyword);
            return;
        }

        var name = Normalize(entry.Name);
        if (name.Length >= 5 && ContainsPhrase(haystack, name))
        {
            Consider(best, symbol, 0.80m, NewsSymbolMatchTypes.Alias);
        }
    }

    private static void Consider(
        Dictionary<string, SymbolExtractionHit> best,
        string symbol,
        decimal confidence,
        string matchType)
    {
        if (best.TryGetValue(symbol, out var existing) && existing.Confidence >= confidence)
        {
            return;
        }

        best[symbol] = new SymbolExtractionHit(symbol, confidence, matchType);
    }

    private static string Normalize(string text)
    {
        var lower = text.ToLowerInvariant();
        lower = NonWord.Replace(lower, " ");
        return MultiSpace.Replace(lower, " ").Trim();
    }

    /// <summary>
    /// Whole-word / consecutive-token match. Rejects substring hits ("uni" ⊂ "unit").
    /// </summary>
    private static bool ContainsPhrase(string haystack, string phrase)
    {
        var needle = Normalize(phrase);
        if (string.IsNullOrWhiteSpace(needle))
        {
            return false;
        }

        var words = needle.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return false;
        }

        if (words.Length == 1)
        {
            return IsUsableToken(words[0]) && ContainsWord(haystack, words[0]);
        }

        // Multi-word aliases ("koç holding", "near protocol") — consecutive tokens only.
        foreach (var word in words)
        {
            if (word.Length < 2)
            {
                return false;
            }
        }

        var hayWords = haystack.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i <= hayWords.Length - words.Length; i++)
        {
            var match = true;
            for (var j = 0; j < words.Length; j++)
            {
                if (!hayWords[i + j].Equals(words[j], StringComparison.OrdinalIgnoreCase))
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUsableToken(string token)
    {
        if (token.Length < 3)
        {
            return false;
        }

        if (AmbiguousTokens.Contains(token))
        {
            return false;
        }

        return true;
    }

    private static bool ContainsWord(string haystack, string token)
    {
        var pattern = $@"(^|[^\p{{L}}\p{{N}}]){Regex.Escape(token)}([^\p{{L}}\p{{N}}]|$)";
        return Regex.IsMatch(haystack, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static IEnumerable<string> SymbolVariants(string symbol)
    {
        var lower = symbol.ToLowerInvariant();

        foreach (var suffix in new[] { "usdt", "usd", "eur", "try", "btc", "eth" })
        {
            if (lower.EndsWith(suffix, StringComparison.Ordinal) && lower.Length > suffix.Length + 1)
            {
                var bas = lower[..^suffix.Length];
                if (IsUsableToken(bas))
                {
                    yield return bas;
                }
            }
        }

        if (symbol.Length == 6 && symbol.All(char.IsLetter))
        {
            var baseCcy = lower[..3];
            var quote = lower[3..];
            yield return $"{baseCcy}/{quote}";
            yield return $"{baseCcy} {quote}";
        }
    }
}
