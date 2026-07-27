using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar;

public enum EconomicEventType
{
    /// <summary>Classifier could not map the title — normal, not an error.</summary>
    Unknown = 0,
    Rates = 1,
    Cpi = 2,
    Gdp = 3,
    Pmi = 4,
    Employment = 5,
    Housing = 6,
    Retail = 7,
    Trade = 8,
    Consumer = 9,
    Speech = 10,
    Energy = 11,
    Inventory = 12,
    Crypto = 13
}

/// <summary>
/// Actual vs forecast only — not market-direction (Positive/Negative).
/// Null when actual or forecast cannot be compared.
/// </summary>
public enum EconomicSurprise
{
    Inline = 0,
    Beat = 1,
    Miss = 2
}

public static class EconomicEventTypeClassifier
{
    public static EconomicEventType Classify(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return EconomicEventType.Unknown;
        }

        var text = title.ToLowerInvariant();

        // Crypto-native titles (rare on ForexFactory, but supported if present).
        if (ContainsAny(text,
                "bitcoin", "btc", "ethereum", "crypto", "halving",
                "spot etf", "bitcoin etf", "sec etf", "digital asset"))
        {
            return EconomicEventType.Crypto;
        }

        if (ContainsAny(text,
                "crude oil inventories", "crude inventories", "eia",
                "petroleum inventories", "gasoline inventories",
                "distillate inventories", "natural gas storage"))
        {
            return EconomicEventType.Inventory;
        }

        if (ContainsAny(text,
                "opec", "crude oil", "wti", "brent", "petroleum",
                "oil production", "oil supply", "natural gas"))
        {
            return EconomicEventType.Energy;
        }

        if (ContainsAny(text,
                "fed chair", "fomc minutes", "fomc member", "ecb president",
                "speech", "press conference", "testimony", "monetary policy report"))
        {
            return EconomicEventType.Speech;
        }

        if (ContainsAny(text, "fed", "fomc", "interest rate", "rate decision", "cash rate", "boj", "ecb", "rba", "snb", "boe", "policy rate"))
        {
            return EconomicEventType.Rates;
        }

        if (ContainsAny(text, "cpi", "inflation", "pce", "ppi", "sppi", "hicp"))
        {
            return EconomicEventType.Cpi;
        }

        if (ContainsAny(text, "gdp"))
        {
            return EconomicEventType.Gdp;
        }

        if (ContainsAny(text, "pmi", "ism"))
        {
            return EconomicEventType.Pmi;
        }

        if (ContainsAny(text, "nfp", "non-farm", "nonfarm", "payroll", "unemployment", "jobless", "employment", "claimant"))
        {
            return EconomicEventType.Employment;
        }

        if (ContainsAny(text, "housing", "home sales", "building permits", "hpi", "pending home"))
        {
            return EconomicEventType.Housing;
        }

        if (ContainsAny(text, "retail sales"))
        {
            return EconomicEventType.Retail;
        }

        if (ContainsAny(text, "trade balance", "current account", "exports", "imports"))
        {
            return EconomicEventType.Trade;
        }

        if (ContainsAny(text, "consumer confidence", "consumer sentiment", "michigan", "zew", "ifo"))
        {
            return EconomicEventType.Consumer;
        }

        return EconomicEventType.Unknown;
    }

    /// <summary>
    /// Class-first affinity for the relevance engine. Wide and deterministic.
    /// </summary>
    public static IReadOnlyList<AssetType> InferAffectedAssetClasses(EconomicEventType eventType)
        => eventType switch
        {
            EconomicEventType.Energy or EconomicEventType.Inventory
                => [AssetType.Commodity, AssetType.Forex],
            EconomicEventType.Crypto
                => [AssetType.Crypto],
            EconomicEventType.Rates or EconomicEventType.Cpi or EconomicEventType.Employment
                or EconomicEventType.Gdp or EconomicEventType.Pmi or EconomicEventType.Speech
                => [AssetType.Forex, AssetType.Equity, AssetType.Crypto, AssetType.Commodity],
            EconomicEventType.Housing or EconomicEventType.Retail
                or EconomicEventType.Trade or EconomicEventType.Consumer
                => [AssetType.Forex, AssetType.Equity],
            _ => [AssetType.Forex]
        };

    /// <summary>
    /// Optional symbol hints for rare, specific titles — not the primary ranking signal.
    /// </summary>
    public static IReadOnlyList<string>? InferAffectedSymbols(string title, EconomicEventType eventType)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var text = title.ToLowerInvariant();
        var hits = new List<string>();

        if (ContainsAny(text, "oil", "opec", "crude", "wti", "brent", "petroleum", "gasoline"))
        {
            hits.Add("WTIUSD");
            hits.Add("BRENTUSD");
        }

        if (ContainsAny(text, "natural gas"))
        {
            hits.Add("NGUSD");
        }

        if (ContainsAny(text, "gold"))
        {
            hits.Add("XAUUSD");
        }

        if (ContainsAny(text, "silver"))
        {
            hits.Add("XAGUSD");
        }

        if (eventType == EconomicEventType.Crypto || ContainsAny(text, "bitcoin", "btc"))
        {
            hits.Add("BTCUSD");
        }

        if (ContainsAny(text, "ethereum", "eth "))
        {
            hits.Add("ETHUSD");
        }

        return hits.Count == 0 ? null : hits.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool ContainsAny(string text, params string[] needles)
        => needles.Any(n => text.Contains(n, StringComparison.Ordinal));
}

public static class EconomicSurpriseCalculator
{
    public static EconomicSurprise? Compare(string? actual, string? forecast)
    {
        if (!TryParseNumber(actual, out var a) || !TryParseNumber(forecast, out var f))
        {
            return null;
        }

        var tolerance = Math.Max(0.0001m, Math.Abs(f) * 0.001m);
        var delta = a - f;
        if (Math.Abs(delta) <= tolerance)
        {
            return EconomicSurprise.Inline;
        }

        return delta > 0 ? EconomicSurprise.Beat : EconomicSurprise.Miss;
    }

    public static bool TryParseNumber(string? raw, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var s = raw.Trim()
            .Replace(",", "", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal);

        var multiplier = 1m;
        if (s.EndsWith('%'))
        {
            s = s[..^1];
        }
        else if (s.EndsWith("K", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1_000m;
            s = s[..^1];
        }
        else if (s.EndsWith("M", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1_000_000m;
            s = s[..^1];
        }
        else if (s.EndsWith("B", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1_000_000_000m;
            s = s[..^1];
        }

        if (!decimal.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        value = parsed * multiplier;
        return true;
    }
}

public static class EconomicOccurrenceId
{
    public static string Build(
        string currency,
        EconomicEventType eventType,
        DateTimeOffset when,
        string title)
    {
        var typeSlug = eventType.ToString().ToLowerInvariant();
        var ccy = string.IsNullOrWhiteSpace(currency) ? "xx" : currency.Trim().ToLowerInvariant();
        var stamp = when.ToUniversalTime().ToString("yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture);
        var titleKey = ShortHash(title);
        return $"{typeSlug}-{ccy}-{stamp}-{titleKey}";
    }

    private static string ShortHash(string title)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(title.Trim().ToLowerInvariant()));
        return Convert.ToHexString(bytes.AsSpan(0, 3)).ToLowerInvariant();
    }
}
