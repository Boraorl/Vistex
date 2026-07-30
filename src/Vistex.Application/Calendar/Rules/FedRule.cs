using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

/// <summary>
/// Central-bank rate decisions / policy prints.
/// Named historically for Fed; currency-gated so BOJ/etc. do not score on BTCUSD.
/// </summary>
public sealed class FedRule : ICalendarRelevanceRule
{
    public string Name => "FedRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (evt.EventType != EconomicEventType.Rates)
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
            AssetType.Commodity when CalendarAssetProfiles.IsOilFamily(asset.Symbol) => 15,
            AssetType.Commodity => 12,
            _ => 0
        };
    }
}
