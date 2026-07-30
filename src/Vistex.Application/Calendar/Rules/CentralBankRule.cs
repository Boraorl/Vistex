using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

/// <summary>Speeches / FOMC minutes / CB press conferences — currency-gated.</summary>
public sealed class CentralBankRule : ICalendarRelevanceRule
{
    public string Name => "CentralBankRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Speech)
        {
            return 0;
        }

        if (!CalendarAssetProfiles.IsMacroCurrencyFor(asset, evt.Currency))
        {
            return CalendarAssetProfiles.UsdRiskSpilloverPoints(asset, evt);
        }

        return asset.Type switch
        {
            AssetType.Forex => 22,
            AssetType.Crypto => 22,
            AssetType.Equity or AssetType.Bist => 14,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 22,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 10,
            AssetType.Commodity => 10,
            _ => 0
        };
    }
}
