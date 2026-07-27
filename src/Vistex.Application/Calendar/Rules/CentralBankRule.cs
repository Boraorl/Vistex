using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

/// <summary>Speeches / FOMC minutes / CB press conferences.</summary>
public sealed class CentralBankRule : ICalendarRelevanceRule
{
    public string Name => "CentralBankRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Speech)
        {
            return 0;
        }

        var ccy = CalendarAssetProfiles.CurrencyCode(evt.Currency);

        return asset.Type switch
        {
            AssetType.Forex when CalendarAssetProfiles.PrimaryCurrencies(asset).Contains(ccy) => 22,
            AssetType.Forex => 0,
            AssetType.Crypto => 22,
            AssetType.Commodity when CalendarAssetProfiles.IsMetalFamily(asset.Symbol) => 22,
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 10,
            AssetType.Commodity => 10,
            _ => 0
        };
    }
}
