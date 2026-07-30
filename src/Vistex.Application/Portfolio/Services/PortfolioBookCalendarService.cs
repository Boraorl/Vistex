using Microsoft.Extensions.Options;
using Vistex.Application.Calendar;
using Vistex.Application.Calendar.Interfaces;
using Vistex.Application.Calendar.Options;
using Vistex.Application.Calendar.Rules;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Portfolio.Dtos;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Domain.Enums;

namespace Vistex.Application.Portfolio.Services;

/// <summary>
/// Book-level calendar relevance: I_b = Σ w_h · R_h, plus covered weight share.
/// Channels: direct (affected symbol hit) · quote-macro · risk-beta.
/// </summary>
public sealed class PortfolioBookCalendarService(
    IPortfolioService portfolioService,
    IEconomicCalendarProvider calendarProvider,
    RelevanceScoringEngine scoringEngine,
    IOptions<CalendarOptions> calendarOptions) : IPortfolioBookCalendarService
{
    private const int BookImpactFloor = 40;
    private const decimal CoveredWeightFloor = 25m;
    private const int MaxResults = 8;

    public async Task<IReadOnlyList<BookRelatedEventDto>> GetBookRelatedAsync(
        string baseCurrency,
        CancellationToken cancellationToken = default)
    {
        var summary = await portfolioService.GetSummaryAsync(baseCurrency, cancellationToken);
        if (summary.Holdings.Count == 0 || summary.TotalMarketValue <= 0)
        {
            return [];
        }

        var opts = calendarOptions.Value;
        var assetThreshold = Math.Clamp(opts.MinimumRelevance, 0, 100);
        var liveWindow = TimeSpan.FromMinutes(Math.Max(0, opts.LiveWindowMinutes));
        var now = DateTimeOffset.UtcNow;

        var weightedHoldings = new List<(HoldingDto Holding, AssetDefinition Asset, decimal Weight)>();
        foreach (var holding in summary.Holdings)
        {
            var asset = AssetCatalog.All.FirstOrDefault(a =>
                a.Symbol.Equals(holding.Symbol, StringComparison.OrdinalIgnoreCase));
            if (asset is null || asset.Type == AssetType.Index)
            {
                continue;
            }

            var weight = holding.MarketValueBase / summary.TotalMarketValue;
            if (weight <= 0)
            {
                continue;
            }

            weightedHoldings.Add((holding, asset, weight));
        }

        if (weightedHoldings.Count == 0)
        {
            return [];
        }

        var events = await calendarProvider.GetThisWeekAsync(cancellationToken);
        var ranked = new List<BookRelatedEventDto>();

        foreach (var evt in events.Where(e => e.When >= now - liveWindow))
        {
            var hits = new List<BookHoldingHitDto>();
            decimal bookImpact = 0;
            decimal coveredWeight = 0;
            var sawCurrencyMatch = false;
            var sawQuoteMacroTheme = false;
            var sawDirect = false;

            var affected = EconomicEventTypeClassifier.InferAffectedSymbols(evt.Title, evt.EventType)
                           ?? Array.Empty<string>();
            var affectedSet = new HashSet<string>(affected, StringComparer.OrdinalIgnoreCase);

            foreach (var (holding, asset, weight) in weightedHoldings)
            {
                var score = scoringEngine.Score(asset, evt, now);
                var relevance = score.Relevance;
                bookImpact += weight * relevance;

                if (relevance >= assetThreshold)
                {
                    coveredWeight += weight;
                }

                if (relevance > 0)
                {
                    hits.Add(new BookHoldingHitDto(
                        holding.Symbol,
                        relevance,
                        Math.Round(weight * 100m, 1)));
                }

                if (score.MatchedRules.Contains("CurrencyMatch", StringComparer.Ordinal))
                {
                    sawCurrencyMatch = true;
                }

                if (affectedSet.Contains(holding.Symbol)
                    || score.MatchedRules.Contains("AffectedSymbolRule", StringComparer.Ordinal))
                {
                    sawDirect = true;
                }

                if (CalendarAssetProfiles.IsMacroCurrencyFor(asset, evt.Currency)
                    && score.MatchedRules.Any(r =>
                        r is "FedRule" or "InflationRule" or "EmploymentRule"
                            or "CentralBankRule" or "GdpRule" or "OilRule" or "CryptoRule"))
                {
                    sawQuoteMacroTheme = true;
                }
            }

            var impactRounded = (int)Math.Round((double)bookImpact, MidpointRounding.AwayFromZero);
            var coveredPct = Math.Round(coveredWeight * 100m, 1);

            if (impactRounded < BookImpactFloor && coveredPct < CoveredWeightFloor)
            {
                continue;
            }

            var channel = sawDirect
                ? "direct"
                : sawCurrencyMatch || sawQuoteMacroTheme
                    ? "quote-macro"
                    : "risk-beta";

            ranked.Add(new BookRelatedEventDto(
                evt.Id,
                evt.When,
                evt.Currency,
                evt.Title,
                evt.Impact,
                evt.EventType,
                Math.Clamp(impactRounded, 0, 100),
                coveredPct,
                channel,
                hits
                    .OrderByDescending(h => h.Relevance)
                    .ThenByDescending(h => h.WeightPercent)
                    .ToArray(),
                affected.Count > 0 ? affected : null,
                evt.Forecast,
                evt.Previous,
                evt.Actual));
        }

        return ranked
            .OrderByDescending(e => e.BookImpact)
            .ThenBy(e => e.When)
            .Take(MaxResults)
            .ToList();
    }
}
