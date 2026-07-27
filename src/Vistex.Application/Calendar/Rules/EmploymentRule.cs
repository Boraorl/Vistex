using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class EmploymentRule : ICalendarRelevanceRule
{
    public string Name => "EmploymentRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Employment)
        {
            return 0;
        }

        var ccy = CalendarAssetProfiles.CurrencyCode(evt.Currency);

        return asset.Type switch
        {
            AssetType.Forex when CalendarAssetProfiles.PrimaryCurrencies(asset).Contains(ccy) => 28,
            AssetType.Forex => 0,
            AssetType.Crypto => 28,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 22,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 10,
            AssetType.Commodity => 12,
            _ => 0
        };
    }
}
