using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;
using Vistex.Infrastructure.Market.Providers;

namespace Vistex.UnitTests.Market;

public class YahooSymbolMapTests
{
    [Theory]
    [InlineData("AAPL", "AAPL")]
    [InlineData("BRK-B", "BRK-B")]
    [InlineData("USDTRY", "USDTRY=X")]
    [InlineData("THYAO", "THYAO.IS")]
    [InlineData("WTIUSD", "CL=F")]
    public void TryGetYahooSymbol_MapsKnownSeries(string catalogSymbol, string expectedYahoo)
    {
        var asset = AssetCatalog.All.Single(a => a.Symbol == catalogSymbol);

        Assert.True(YahooSymbolMap.TryGetYahooSymbol(asset, out var yahoo));
        Assert.Equal(expectedYahoo, yahoo);
    }

    [Fact]
    public void TryGetYahooSymbol_SkipsCrypto()
    {
        var asset = AssetCatalog.All.Single(a => a.Symbol == "BTCUSD");

        Assert.False(YahooSymbolMap.TryGetYahooSymbol(asset, out _));
    }

    [Fact]
    public void TryGetYahooSymbol_SkipsSpotGoldToAvoidFuturesMismatch()
    {
        var asset = AssetCatalog.All.Single(a => a.Symbol == "XAUUSD");

        Assert.Equal(AssetType.Commodity, asset.Type);
        Assert.False(YahooSymbolMap.TryGetYahooSymbol(asset, out _));
    }
}
