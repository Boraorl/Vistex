using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class InflationRule : ICalendarRelevanceRule
{
    public string Name => "InflationRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Cpi)
        {
            return 0;
        }

        var ccy = CalendarAssetProfiles.CurrencyCode(evt.Currency);

        return asset.Type switch
        {
            AssetType.Forex when CalendarAssetProfiles.PrimaryCurrencies(asset).Contains(ccy) => 30,
            AssetType.Forex => 0,
            AssetType.Crypto => 30,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 30,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 10,
            AssetType.Commodity => 15,
            _ => 0
        };
    }
}
