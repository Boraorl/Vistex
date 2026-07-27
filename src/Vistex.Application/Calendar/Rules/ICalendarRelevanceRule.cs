using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;

namespace Vistex.Application.Calendar.Rules;

/// <summary>
/// Additive relevance rule. Operates on normalized <see cref="EconomicEventDto"/> only —
/// no provider/feed dependency.
/// </summary>
public interface ICalendarRelevanceRule
{
    string Name { get; }

    /// <returns>Points to add (0 = no match).</returns>
    int Evaluate(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now);
}
