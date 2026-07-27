namespace Vistex.Infrastructure.News;

/// <summary>
/// Static publisher reliability weights for importance scoring (0–1).
/// Event-level score uses the max across the canonical source + also-reported sources.
/// </summary>
public static class NewsSourceReliabilityCatalog
{
    public const decimal DefaultReliability = 0.55m;

    private static readonly Dictionary<string, decimal> Scores = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Reuters"] = 1.00m,
        ["Bloomberg"] = 1.00m,
        ["WSJ Markets"] = 0.95m,
        ["Wall Street Journal"] = 0.95m,
        ["Financial Times"] = 0.95m,
        ["BBC Business"] = 0.90m,
        ["Guardian Business"] = 0.88m,
        ["CNBC"] = 0.85m,
        ["CNN Business"] = 0.82m,
        ["MarketWatch"] = 0.80m,
        ["Yahoo Finance"] = 0.75m,
        ["NPR Business"] = 0.78m,
        ["CoinDesk"] = 0.80m,
        ["The Block"] = 0.78m,
        ["Cointelegraph"] = 0.72m,
        ["Decrypt"] = 0.70m,
    };

    public static decimal For(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return DefaultReliability;
        }

        return Scores.TryGetValue(source.Trim(), out var score)
            ? score
            : DefaultReliability;
    }

    public static decimal MaxFor(IEnumerable<string> sources)
    {
        var max = DefaultReliability;
        var any = false;
        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            any = true;
            var score = For(source);
            if (score > max)
            {
                max = score;
            }
        }

        return any ? max : DefaultReliability;
    }
}
