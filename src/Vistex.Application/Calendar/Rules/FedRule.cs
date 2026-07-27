using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class FedRule : ICalendarRelevanceRule
{
    public string Name => "FedRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Rates)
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
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 15,
            AssetType.Commodity => 12,
            _ => 0
        };
    }
}
