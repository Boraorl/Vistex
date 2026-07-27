using System.Text.RegularExpressions;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Models;
using Vistex.Domain.News;

namespace Vistex.Infrastructure.News;

/// <summary>
/// Rule-based headline → symbol matcher. Aliases + ticker variants against a live asset catalog.
/// </summary>
public sealed class NewsSymbolExtractor(INewsSymbolCatalog catalog) : INewsSymbolExtractor
{
    private static readonly Regex NonWord = new(@"[^a-z0-9\s./-]+", RegexOptions.Compiled);
    private static readonly Regex MultiSpace = new(@"\s+", RegexOptions.Compiled);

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
            if (alias.Length < 3)
            {
                continue;
            }

            if (ContainsPhrase(haystack, alias))
            {
                Consider(best, symbol, 0.88m, NewsSymbolMatchTypes.Alias);
                return;
            }
        }

        var ticker = symbol.ToLowerInvariant();
        // Short tickers (NOW, LIN, …) collide with English words — require aliases.
        if (ticker.Length >= 4 && ContainsTicker(haystack, ticker))
        {
            Consider(best, symbol, 0.95m, NewsSymbolMatchTypes.Ticker);
            return;
        }

        foreach (var variant in SymbolVariants(symbol))
        {
            if (variant.Length < 4)
            {
                continue;
            }

            if (ContainsPhrase(haystack, variant) || ContainsTicker(haystack, variant))
            {
                Consider(best, symbol, 0.72m, NewsSymbolMatchTypes.Keyword);
                return;
            }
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

    private static bool ContainsPhrase(string haystack, string phrase)
    {
        var needle = Normalize(phrase);
        if (string.IsNullOrWhiteSpace(needle))
        {
            return false;
        }

        return haystack.Contains(needle, StringComparison.Ordinal);
    }

    private static bool ContainsTicker(string haystack, string ticker)
    {
        var pattern = $@"(^|[^a-z0-9]){Regex.Escape(ticker)}([^a-z0-9]|$)";
        return Regex.IsMatch(haystack, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static IEnumerable<string> SymbolVariants(string symbol)
    {
        var lower = symbol.ToLowerInvariant();
        yield return lower;

        foreach (var suffix in new[] { "usdt", "usd", "eur", "try", "btc", "eth" })
        {
            if (lower.EndsWith(suffix, StringComparison.Ordinal) && lower.Length > suffix.Length + 1)
            {
                yield return lower[..^suffix.Length];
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
