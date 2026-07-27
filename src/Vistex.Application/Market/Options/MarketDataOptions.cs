namespace Vistex.Application.Market.Options;

public sealed class MarketDataOptions
{
    public const string SectionName = "MarketData";

    /// <summary>Legacy single-interval fallback (seconds).</summary>
    public int IngestionIntervalSeconds { get; set; } = 20;

    /// <summary>CoinGecko crypto refresh interval.</summary>
    public int CryptoIntervalSeconds { get; set; } = 10;

    /// <summary>Redis TTL for latest quotes cache.</summary>
    public int QuoteCacheSeconds { get; set; } = 300;
}
