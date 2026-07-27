using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;

namespace Vistex.Application.Calendar.Rules;

public sealed class AffectedSymbolRule : ICalendarRelevanceRule
{
    public string Name => "AffectedSymbol";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        var affected = EconomicEventTypeClassifier.InferAffectedSymbols(evt.Title, evt.EventType);
        if (affected is null)
        {
            return 0;
        }

        return affected.Any(s => s.Equals(asset.Symbol, StringComparison.OrdinalIgnoreCase))
            ? 15
            : 0;
    }
}
