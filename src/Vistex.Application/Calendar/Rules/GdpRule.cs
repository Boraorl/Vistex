using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class GdpRule : ICalendarRelevanceRule
{
    public string Name => "GdpRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Gdp)
        {
            return 0;
        }

        if (!CalendarAssetProfiles.IsMacroCurrencyFor(asset, evt.Currency))
        {
            return 0;
        }

        return asset.Type switch
        {
            AssetType.Forex => 22,
            AssetType.Crypto => 12,
            AssetType.Equity or AssetType.Bist => 10,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 18,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 15,
            AssetType.Commodity => 15,
            _ => 0
        };
    }
}
