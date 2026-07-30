using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Dtos;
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

    /// <summary>
    /// Whether this event's currency is a legitimate macro driver for the asset.
    /// Forex: either leg. USD-quoted crypto/commodities/US equities: USD only (not every G10 CB print).
    /// </summary>
    public static bool IsMacroCurrencyFor(AssetDefinition asset, string? eventCurrency)
    {
        var ccy = CurrencyCode(eventCurrency);
        if (string.IsNullOrEmpty(ccy) || ccy == "—")
        {
            return false;
        }

        if (asset.Type == AssetType.Forex)
        {
            return PrimaryCurrencies(asset).Contains(ccy);
        }

        // BTCUSD / XAUUSD / WTIUSD / AAPL etc. — US prints matter; BOJ/RBA do not auto-qualify.
        if (IsUsdQuoted(asset))
        {
            return ccy.Equals("USD", StringComparison.OrdinalIgnoreCase);
        }

        return PrimaryCurrencies(asset).Contains(ccy);
    }

    /// <summary>
    /// Soft global-risk spillover: non-USD-quoted equities still feel High US macro, weakly.
    /// </summary>
    public static int UsdRiskSpilloverPoints(AssetDefinition asset, EconomicEventDto evt)
    {
        if (asset.Type is not (AssetType.Equity or AssetType.Bist))
        {
            return 0;
        }

        if (evt.Impact != EconomicImpact.High)
        {
            return 0;
        }

        if (!CurrencyCode(evt.Currency).Equals("USD", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        // Already covered by quote-macro path.
        if (IsMacroCurrencyFor(asset, evt.Currency))
        {
            return 0;
        }

        return evt.EventType switch
        {
            EconomicEventType.Rates or EconomicEventType.Cpi
                or EconomicEventType.Employment or EconomicEventType.Speech => 12,
            _ => 0
        };
    }
}
