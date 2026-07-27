using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

/// <summary>Shared asset helpers for calendar relevance rules.</summary>
internal static class CalendarAssetProfiles
{
    public static bool IsOilFamily(string symbol)
    {
        var s = symbol.ToUpperInvariant();
        return s is "WTIUSD" or "BRENTUSD" or "HOUSD" or "NGUSD";
    }

    public static bool IsMetalFamily(string symbol)
    {
        var s = symbol.ToUpperInvariant();
        return s is "XAUUSD" or "XAGUSD" or "PLUSD" or "PAUSD";
    }

    public static bool IsUsdQuoted(AssetDefinition asset)
        => asset.QuoteCurrency.Equals("USD", StringComparison.OrdinalIgnoreCase)
           || asset.BaseCurrency.Equals("USD", StringComparison.OrdinalIgnoreCase);

    public static HashSet<string> PrimaryCurrencies(AssetDefinition asset)
    {
        if (asset.Type == AssetType.Forex)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                asset.BaseCurrency,
                asset.QuoteCurrency
            };
        }

        return new HashSet<string>(StringComparer.OrdinalIgnoreCase) { asset.QuoteCurrency };
    }

    public static string CurrencyCode(string? currency)
        => (currency ?? string.Empty).Trim().ToUpperInvariant();
}
