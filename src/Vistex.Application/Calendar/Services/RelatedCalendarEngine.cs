using Microsoft.Extensions.Options;
using Vistex.Application.Calendar.Dtos;
using Vistex.Application.Calendar.Interfaces;
using Vistex.Application.Calendar.Options;
using Vistex.Application.Calendar.Rules;
using Vistex.Application.Market.Catalog;

namespace Vistex.Application.Calendar.Services;

public sealed class RelatedCalendarEngine(
    IEconomicCalendarProvider provider,
    RelevanceScoringEngine scoringEngine,
    IOptions<CalendarOptions> options) : IRelatedCalendarEngine
{
    public async Task<IReadOnlyList<RelatedEconomicEventDto>> GetRelatedAsync(
        string symbol,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return [];
        }

        var upper = symbol.Trim().ToUpperInvariant();
        var asset = AssetCatalog.All.FirstOrDefault(a =>
            a.Symbol.Equals(upper, StringComparison.OrdinalIgnoreCase));

        if (asset is null)
        {
            return [];
        }

        // Equity / BIST: no related calendar card in v1 — keep engine honest.
        if (asset.Type is Domain.Enums.AssetType.Equity or Domain.Enums.AssetType.Bist
            or Domain.Enums.AssetType.Index)
        {
            return [];
        }

        var opts = options.Value;
        var minRelevance = Math.Clamp(opts.MinimumRelevance, 0, 100);
        var maxResults = Math.Max(1, opts.MaxResults);
        var liveWindow = TimeSpan.FromMinutes(Math.Max(0, opts.LiveWindowMinutes));
        var includeBreakdown = opts.IncludeScoreBreakdown;

        var events = await provider.GetThisWeekAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var ranked = events
            .Where(e => e.When >= now - liveWindow)
            .Select(e =>
            {
                var score = scoringEngine.Score(asset, e, now);
                var affected = EconomicEventTypeClassifier.InferAffectedSymbols(e.Title, e.EventType);
                return new RelatedEconomicEventDto(
                    e.Id,
                    e.When,
                    e.Currency,
                    e.Title,
                    e.Impact,
                    e.EventType,
                    score.Relevance,
                    e.Surprise,
                    e.Forecast,
                    e.Previous,
                    e.Actual,
                    affected,
                    includeBreakdown ? score.MatchedRules : null);
            })
            .Where(e => e.Relevance >= minRelevance)
            .OrderByDescending(e => e.Relevance)
            .ThenBy(e => e.When)
            .Take(maxResults)
            .ToList();

        return ranked;
    }
}
