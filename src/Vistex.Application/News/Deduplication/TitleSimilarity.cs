using System.Text;
using System.Text.RegularExpressions;

namespace Vistex.Application.News.Deduplication;

public static partial class TitleSimilarity
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "a", "an", "the", "and", "or", "of", "to", "in", "on", "for", "is", "are",
        "with", "as", "at", "by", "from", "its", "it", "this", "that", "be", "will",
        "after", "over", "into", "amid", "than", "vs"
    };

    /// <summary>
    /// Jaccard similarity of significant word tokens. Deterministic, dependency-free —
    /// good enough to catch "same story, different headline" across sources without
    /// requiring an ML/embedding service.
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

        return union == 0 ? 0 : (double)intersection / union;
    }

    private static HashSet<string> Tokenize(string title)
    {
        var normalized = NonWordPattern().Replace(title.ToLowerInvariant(), " ");
        return normalized
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length >= 3 && !StopWords.Contains(word))
            .ToHashSet(StringComparer.Ordinal);
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonWordPattern();
}
