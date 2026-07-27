using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;

namespace Vistex.Application.Calendar.Rules;

public sealed class Upcoming24HoursRule : ICalendarRelevanceRule
{
    public string Name => "Upcoming24Hours";

    public int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        var delta = evt.When - now;
        // Live window already handled by engine filter; reward near-term upcoming (and just-live).
        if (delta <= TimeSpan.FromHours(24) && delta >= TimeSpan.FromHours(-1))
        {
            return 10;
        }

        return 0;
    }
}
