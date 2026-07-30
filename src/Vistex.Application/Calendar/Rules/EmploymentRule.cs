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

        if (!CalendarAssetProfiles.IsMacroCurrencyFor(asset, evt.Currency))
        {
            return CalendarAssetProfiles.UsdRiskSpilloverPoints(asset, evt);
        }

        return asset.Type switch
        {
            AssetType.Forex => 28,
            AssetType.Crypto => 28,
            AssetType.Equity or AssetType.Bist => 16,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 22,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 10,
            AssetType.Commodity => 12,
            _ => 0
        };
    }
}
