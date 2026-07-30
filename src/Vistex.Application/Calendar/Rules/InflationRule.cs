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

        if (!CalendarAssetProfiles.IsMacroCurrencyFor(asset, evt.Currency))
        {
            return CalendarAssetProfiles.UsdRiskSpilloverPoints(asset, evt);
        }

        return asset.Type switch
        {
            AssetType.Forex => 30,
            AssetType.Crypto => 30,
            AssetType.Equity or AssetType.Bist => 18,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 30,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 10,
            AssetType.Commodity => 15,
            _ => 0
        };
    }
}
