using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Vistex.Application.News.Deduplication;

public static partial class TitleSimilarity
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "a", "an", "the", "and", "or", "of", "to", "in", "on", "for", "is", "are",
        "with", "as", "at", "by", "from", "its", "it", "this", "that", "be", "will",
        "after", "over", "into", "amid", "than", "vs", "but",
        // Turkish function words that dilute Jaccard on TR wires.
        "ve", "ile", "icin", "için", "bir", "bu", "da", "de", "mi", "mu", "ne",
    };

    /// <summary>
    /// Similarity of significant word tokens. Uses Jaccard plus a containment boost so
    /// "short headline" vs "short headline + extra clause" still merge across sources.
    /// </summary>
    public static double Compute(string titleA, string titleB)
    {
        var tokensA = Tokenize(titleA);
        var tokensB = Tokenize(titleB);

        if (tokensA.Count == 0 || tokensB.Count == 0)
        {
            return 0;
        }

        var intersection = tokensA.Intersect(tokensB).Count();
        var union = tokensA.Union(tokensB).Count();
        if (union == 0)
        {
            return 0;
        }

        var jaccard = (double)intersection / union;
        var minCount = Math.Min(tokensA.Count, tokensB.Count);
        var containment = (double)intersection / minCount;

        // One title is essentially a prefix/core of the other.
        if (containment >= 0.85 && intersection >= 4)
        {
            return Math.Max(jaccard, containment);
        }

        // Strong shared core with a longer divergent clause (common on wires).
        if (containment >= 0.75 && intersection >= 5)
        {
            return Math.Max(jaccard, 0.62);
        }

        return jaccard;
    }

    private static HashSet<string> Tokenize(string title)
    {
        var folded = Fold(title);
        var normalized = NonWordPattern().Replace(folded, " ");
        return normalized
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length >= 3 && !StopWords.Contains(word))
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Lowercase + strip diacritics so Turkish (İ/ı/ş…) and Latin headlines share tokens.
    /// </summary>
    private static string Fold(string title)
    {
        var lower = title.ToLowerInvariant();
        var decomposed = lower.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark
                || category == UnicodeCategory.SpacingCombiningMark)
            {
                continue;
            }

            sb.Append(ch switch
            {
                'ı' => 'i',
                'İ' => 'i',
                _ => ch
            });
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NonWordPattern();
}
