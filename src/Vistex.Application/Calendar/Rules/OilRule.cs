using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;
using Vistex.Domain.Enums;

namespace Vistex.Application.Calendar.Rules;

public sealed class OilRule : ICalendarRelevanceRule
{
    public string Name => "OilRule";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        if (!CalendarAssetProfiles.IsOilFamily(asset.Symbol))
        {
            return 0;
        }

        var title = evt.Title.ToLowerInvariant();
        var isEnergyEvent = evt.EventType is EconomicEventType.Energy or EconomicEventType.Inventory;
        var oilTitle = ContainsAny(title, "oil", "opec", "crude", "wti", "brent", "petroleum", "gasoline", "eia");
        var gasTitle = ContainsAny(title, "natural gas");

        if (asset.Symbol.Equals("NGUSD", StringComparison.OrdinalIgnoreCase))
        {
            if (gasTitle || isEnergyEvent)
            {
                return 35;
            }

            return 0;
        }

        if (isEnergyEvent || oilTitle)
        {
            // Nat-gas-only titles should not max-boost WTI/Brent.
            if (gasTitle && !oilTitle && evt.EventType != EconomicEventType.Inventory)
            {
                return 12;
            }

            if (gasTitle && !oilTitle && evt.EventType == EconomicEventType.Inventory)
            {
                return 18;
            }

            return 35;
        }

        return 0;
    }

    private static bool ContainsAny(string text, params string[] needles)
        => needles.Any(n => text.Contains(n, StringComparison.Ordinal));
}
