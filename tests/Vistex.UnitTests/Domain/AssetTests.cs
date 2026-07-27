using Vistex.Domain.Enums;
using Vistex.Domain.Market;

namespace Vistex.UnitTests.Domain;

public class AssetTests
{
    [Fact]
    public void Create_NormalizesSymbolToUpperCase()
    {
        var asset = Asset.Create("usdtry", "US Dollar / TRY", AssetType.Forex, "USD", "TRY");

        Assert.Equal("USDTRY", asset.Symbol);
        Assert.Equal("USD", asset.BaseCurrency);
        Assert.Equal("TRY", asset.QuoteCurrency);
    }
}
