using Vistex.Application.Market.Freshness;
using Vistex.Domain.Enums;

namespace Vistex.UnitTests.Market;

public sealed class PriceFreshnessPolicyTests
{
    [Theory]
    [InlineData("finnhub:ws", PriceQuoteCapability.Realtime)]
    [InlineData("finnhub:equities", PriceQuoteCapability.NearRealtime)]
    [InlineData("coingecko", PriceQuoteCapability.NearRealtime)]
    [InlineData("twelvedata:forex", PriceQuoteCapability.Delayed)]
    [InlineData("twelvedata:bist", PriceQuoteCapability.Delayed)]
    public void ResolveCapability_from_source(string source, PriceQuoteCapability expected)
    {
        Assert.Equal(expected, PriceFreshnessPolicy.ResolveCapability(source));
    }

    [Fact]
    public void Fallback_uses_asset_type_when_source_unknown()
    {
        Assert.Equal(
            PriceQuoteCapability.NearRealtime,
            PriceFreshnessPolicy.ResolveCapability(null, AssetType.Crypto));
        Assert.Equal(
            PriceQuoteCapability.Delayed,
            PriceFreshnessPolicy.ResolveCapability("mystery", AssetType.Bist));
    }

    [Fact]
    public void Realtime_30s_is_fresh_2m_is_delayed()
    {
        var now = DateTimeOffset.Parse("2026-07-27T15:00:00Z");
        Assert.Equal(
            PriceFreshnessTone.Fresh,
            PriceFreshnessPolicy.Evaluate(now.AddSeconds(-20), now, "finnhub:ws"));
        Assert.Equal(
            PriceFreshnessTone.Delayed,
            PriceFreshnessPolicy.Evaluate(now.AddMinutes(-1), now, "finnhub:ws"));
        Assert.Equal(
            PriceFreshnessTone.Stale,
            PriceFreshnessPolicy.Evaluate(now.AddMinutes(-5), now, "finnhub:ws"));
    }

    [Fact]
    public void Twelvedata_15m_still_fresh()
    {
        var now = DateTimeOffset.Parse("2026-07-27T15:00:00Z");
        Assert.Equal(
            PriceFreshnessTone.Fresh,
            PriceFreshnessPolicy.Evaluate(now.AddMinutes(-10), now, "twelvedata:forex"));
    }
}
