using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;

namespace Vistex.Application.Calendar.Rules;

public sealed class HighImpactRule : ICalendarRelevanceRule
{
    public string Name => "HighImpact";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
        => evt.Impact switch
        {
            EconomicImpact.High => 20,
            EconomicImpact.Medium => 10,
            _ => 0
        };
}
