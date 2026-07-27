using Vistex.Domain.Enums;

namespace Vistex.Application.Market.Freshness;

/// <summary>
/// Provider delivery capability — not asset class. Source maps here; class is only a fallback.
/// </summary>
public enum PriceQuoteCapability
{
    Realtime = 1,
    NearRealtime = 2,
    Delayed = 3,
    EndOfDay = 4
}

public enum PriceFreshnessTone
{
    Fresh = 1,
    Delayed = 2,
    Stale = 3
}

public readonly record struct PriceFreshnessThresholds(TimeSpan FreshMax, TimeSpan DelayedMax);

/// <summary>
/// Quote source → capability → age bands. UI only needs <c>QuotedAt</c> + <c>Source</c>.
/// </summary>
public static class PriceFreshnessPolicy
{
    public static PriceQuoteCapability ResolveCapability(string? source, AssetType? fallbackType = null)
    {
        var s = (source ?? string.Empty).Trim().ToLowerInvariant();

        if (s.Contains("finnhub:ws", StringComparison.Ordinal) || s.EndsWith(":ws", StringComparison.Ordinal))
        {
            return PriceQuoteCapability.Realtime;
        }

        if (s.StartsWith("finnhub", StringComparison.Ordinal))
        {
            return PriceQuoteCapability.NearRealtime;
        }

        if (s.StartsWith("coingecko", StringComparison.Ordinal))
        {
            return PriceQuoteCapability.NearRealtime;
        }

        if (s.StartsWith("twelvedata", StringComparison.Ordinal))
        {
            return PriceQuoteCapability.Delayed;
        }

        // Unknown / missing source — asset class default only.
        return fallbackType switch
        {
            AssetType.Crypto => PriceQuoteCapability.NearRealtime,
            AssetType.Equity or AssetType.Index => PriceQuoteCapability.NearRealtime,
            AssetType.Bist or AssetType.Forex or AssetType.Commodity => PriceQuoteCapability.Delayed,
            _ => PriceQuoteCapability.Delayed
        };
    }

    public static PriceFreshnessThresholds ThresholdsFor(PriceQuoteCapability capability)
        => capability switch
        {
            PriceQuoteCapability.Realtime => new(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)),
            PriceQuoteCapability.NearRealtime => new(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10)),
            PriceQuoteCapability.Delayed => new(TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(45)),
            PriceQuoteCapability.EndOfDay => new(TimeSpan.FromHours(6), TimeSpan.FromHours(24)),
            _ => new(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30))
        };

    public static PriceFreshnessTone Evaluate(
        DateTimeOffset quotedAt,
        DateTimeOffset now,
        string? source,
        AssetType? fallbackType = null)
    {
        var capability = ResolveCapability(source, fallbackType);
        var bands = ThresholdsFor(capability);
        var age = now - quotedAt;
        if (age < TimeSpan.Zero)
        {
            age = TimeSpan.Zero;
        }

        if (age <= bands.FreshMax)
        {
            return PriceFreshnessTone.Fresh;
        }

        if (age <= bands.DelayedMax)
        {
            return PriceFreshnessTone.Delayed;
        }

        return PriceFreshnessTone.Stale;
    }
}
