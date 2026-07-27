using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Market.Catalog;

namespace Vistex.Application.Calendar.Rules;

public sealed record RelevanceScoreResult(
    int Relevance,
    IReadOnlyList<string> MatchedRules);

/// <summary>
/// Walks all registered <see cref="ICalendarRelevanceRule"/> instances and sums points.
/// Provider-agnostic: only sees normalized <see cref="EconomicEventDto"/>.
/// </summary>
public sealed class RelevanceScoringEngine(IEnumerable<ICalendarRelevanceRule> rules)
{
    private readonly IReadOnlyList<ICalendarRelevanceRule> _rules = rules.ToArray();

    public RelevanceScoreResult Score(AssetDefinition asset, EconomicEventDto evt, DateTimeOffset now)
    {
        var matched = new List<string>();
        var total = 0;

        foreach (var rule in _rules)
        {
            var points = rule.Evaluate(asset, evt, now);
            if (points <= 0)
            {
                continue;
            }

            total += points;
            matched.Add(rule.Name);
        }

        return new RelevanceScoreResult(Math.Clamp(total, 0, 100), matched);
    }
}
