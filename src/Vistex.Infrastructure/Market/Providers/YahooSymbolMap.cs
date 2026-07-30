using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// Maps Vistex catalog symbols to Yahoo Finance chart tickers.
/// Only returns a ticker when it represents the same traded series (no synthetic crosses / gap fills).
/// </summary>
public static class YahooSymbolMap
{
    // Continuous futures closes for commodities that are already futures-linked in live quotes.
    // Gold/silver (XAU/XAG) stay unmapped: live is spot while Yahoo only exposes futures — mixing would mislead.
    private static readonly Dictionary<string, string> CommodityYahoo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WTIUSD"] = "CL=F",
        ["BRENTUSD"] = "BZ=F",
        ["NGUSD"] = "NG=F",
        ["HGUSD"] = "HG=F",
        ["PLUSD"] = "PL=F",
        ["PAUSD"] = "PA=F",
        ["HOUSD"] = "HO=F",
        ["WHEATUSD"] = "ZW=F",
        ["CORNUSD"] = "ZC=F",
        ["SOYUSD"] = "ZS=F",
        ["COFFEEUSD"] = "KC=F",
        ["COTTONUSD"] = "CT=F",
        ["SUGARUSD"] = "SB=F",
    };

    public static bool TryGetYahooSymbol(AssetDefinition asset, out string yahooSymbol)
    {
        yahooSymbol = string.Empty;

        switch (asset.Type)
        {
            case AssetType.Equity:
                yahooSymbol = asset.Symbol;
                return true;

            case AssetType.Bist:
                yahooSymbol = $"{asset.Symbol}.IS";
                return true;

            case AssetType.Forex:
                // Direct pair only (e.g. USDTRY=X). No inverted synthetic rates.
                yahooSymbol = $"{asset.Symbol}=X";
                return true;

            case AssetType.Commodity:
                return CommodityYahoo.TryGetValue(asset.Symbol, out yahooSymbol!);

            default:
                // Crypto stays on CoinGecko — do not mix providers for the same chart.
                return false;
        }
    }
}
