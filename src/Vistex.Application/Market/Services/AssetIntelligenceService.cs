using Vistex.Application.Calendar.Interfaces;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.News.Interfaces;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Domain.Enums;

namespace Vistex.Application.Market.Services;

/// <summary>
/// BFF-style aggregation over existing services — no new persistence / event bus.
/// Summary only: do not grow into a full asset page payload.
/// </summary>
public sealed class AssetIntelligenceService(
    IQuoteService quoteService,
    INewsService newsService,
    IRelatedCalendarEngine relatedCalendar,
    IPortfolioService portfolioService,
    IMarketScheduleService marketSchedule) : IAssetIntelligenceService
{
    public async Task<AssetIntelligenceDto?> GetAsync(
        string symbol,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return null;
        }

        var upper = symbol.Trim().ToUpperInvariant();
        var catalog = AssetCatalog.All.FirstOrDefault(a =>
            a.Symbol.Equals(upper, StringComparison.OrdinalIgnoreCase));

        var quotes = await quoteService.GetLatestQuotesAsync(cancellationToken);
        var quote = quotes.FirstOrDefault(q =>
            q.Symbol.Equals(upper, StringComparison.OrdinalIgnoreCase));

        if (catalog is null && quote is null)
        {
            return null;
        }

        var assetType = catalog?.Type ?? ParseType(quote!.Type);
        var name = catalog?.Name ?? quote?.Name ?? upper;
        var typeLabel = assetType.ToString();

        var market = marketSchedule.GetStatus(assetType, DateTimeOffset.UtcNow);

        // NewsReader uses a scoped DbContext — do not parallelize news calls on the same scope.
        var impactList = await newsService.GetImpactAsync(24, 200, cancellationToken);
        var articles = await newsService.GetLatestAsync(40, upper, cancellationToken: cancellationToken);
        var portfolio = await SafePortfolioAsync(cancellationToken);
        var related = await relatedCalendar.GetRelatedAsync(upper, cancellationToken);

        var impact = impactList.FirstOrDefault(i =>
            i.Symbol.Equals(upper, StringComparison.OrdinalIgnoreCase));

        var coverage = impact?.ArticleCount ?? articles.Count;
        var highStories = articles
            .Where(a => string.Equals(a.Importance, "High", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.PublishedAt)
            .ToList();
        var highCount = highStories.Count;
        AssetHighImportanceStoryDto? latestHigh = null;
        var top = highStories.FirstOrDefault();
        if (top is not null)
        {
            latestHigh = new AssetHighImportanceStoryDto(top.Id, top.Title, top.PublishedAt);
        }

        decimal? weight = null;
        if (portfolio is not null)
        {
            var slice = portfolio.AllocationByAsset.FirstOrDefault(s =>
                s.Key.Equals(upper, StringComparison.OrdinalIgnoreCase));
            if (slice is not null)
            {
                weight = slice.Percent;
            }
        }

        AssetNextCalendarEventDto? nextEvent = null;
        var next = related.OrderBy(e => e.When).FirstOrDefault();
        if (next is not null)
        {
            nextEvent = new AssetNextCalendarEventDto(
                next.Id,
                next.Title,
                next.When,
                next.Currency,
                next.Impact.ToString(),
                next.Relevance);
        }

        return new AssetIntelligenceDto(
            upper,
            name,
            typeLabel,
            quote?.Price,
            quote?.QuoteCurrency,
            quote?.ChangePercent24h,
            quote?.Source,
            quote?.QuotedAt,
            market,
            coverage,
            highCount,
            latestHigh,
            weight,
            nextEvent);
    }

    private async Task<Portfolio.Dtos.PortfolioSummaryDto?> SafePortfolioAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            return await portfolioService.GetSummaryAsync("USD", cancellationToken);
        }
        catch
        {
            return null;
        }
    }

    private static AssetType ParseType(string type)
    {
        if (Enum.TryParse<AssetType>(type, ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return AssetType.Equity;
    }
}
