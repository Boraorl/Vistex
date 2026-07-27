using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class CurrencyMatchRule : ICalendarRelevanceRule
{
    public string Name => "CurrencyMatch";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        var ccy = CalendarAssetProfiles.CurrencyCode(evt.Currency);
        if (string.IsNullOrEmpty(ccy) || ccy == "—")
        {
            return 0;
        }

        if (CalendarAssetProfiles.PrimaryCurrencies(asset).Contains(ccy))
        {
            return asset.Type == AssetType.Forex ? 40 : 25;
        }

        // Secondary USD for USD-quoted crypto/commodity (oil etc.).
        if (ccy == "USD" && CalendarAssetProfiles.IsUsdQuoted(asset) && asset.Type != AssetType.Forex)
        {
            return CalendarAssetProfiles.IsOilFamily(asset.Symbol) ? 12 : 15;
        }

        return 0;
    }
}
