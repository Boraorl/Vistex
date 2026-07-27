using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

/// <summary>
/// Local-first chart composition. Order: Redis cache → local minute-bucket
/// history (if it covers enough of the requested window) → external provider
/// (crypto only today) → cache whichever result we return.
///
/// Local history quality improves passively over time as ingestion/streaming
/// keep recording buckets — a symbol with no external chart provider
/// (equities, FX, BIST, commodities) still gets a chart once enough buckets
/// exist, even though it starts out empty right after deploy.
/// </summary>
public sealed class ChartService(
    IChartCache chartCache,
    IPriceHistoryStore historyStore,
    ICryptoChartProvider cryptoChartProvider,
    ILogger<ChartService> logger) : IChartService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    // Local history is only preferred over a richer external provider once it
    // covers a meaningful chunk of the requested window — otherwise a crypto
    // symbol with 2 minutes of buckets would show a near-flat line instead of
    // CoinGecko's full range.
    private const double MinLocalCoverageRatio = 0.6;
    private const int MinLocalPoints = 2;

    public async Task<ChartResultDto?> GetChartAsync(
        string symbol,
        int days,
        CancellationToken cancellationToken = default)
    {
        var upper = symbol.Trim().ToUpperInvariant();

        var cached = await chartCache.GetAsync(upper, days, cancellationToken);
        if (cached is not null)
        {
            logger.LogInformation("[Chart] Redis HIT {Symbol} {Days}d", upper, days);
            return cached;
        }

        logger.LogInformation("[Chart] Redis MISS {Symbol} {Days}d", upper, days);

        var now = DateTimeOffset.UtcNow;
        var from = now - TimeSpan.FromDays(days);
        var localPoints = await historyStore.GetHistoryAsync(upper, from, now, cancellationToken);

        if (HasGoodCoverage(localPoints, days))
        {
            logger.LogInformation(
                "[Chart] Local History HIT {Symbol} {Days}d ({Count} points)", upper, days, localPoints.Count);
            var chart = ToChart(upper, days, localPoints);
            await chartCache.SetAsync(upper, days, chart, CacheTtl, cancellationToken);
            return chart;
        }

        var provider = await cryptoChartProvider.GetChartAsync(upper, days, cancellationToken);
        if (provider is not null)
        {
            logger.LogInformation(
                "[Chart] Provider Fallback {Symbol} {Days}d ({Count} points)", upper, days, provider.Points.Count);
            await chartCache.SetAsync(upper, days, provider, CacheTtl, cancellationToken);
            return provider;
        }

        if (localPoints.Count > 0)
        {
            // No external provider for this asset class (equities/FX/BIST/commodities) —
            // sparse real data beats no chart at all, and it fills in over time.
            logger.LogInformation(
                "[Chart] Local History (sparse) {Symbol} {Days}d ({Count} points)", upper, days, localPoints.Count);
            var chart = ToChart(upper, days, localPoints);
            await chartCache.SetAsync(upper, days, chart, CacheTtl, cancellationToken);
            return chart;
        }

        logger.LogInformation("[Chart] Unavailable {Symbol} {Days}d", upper, days);
        return null;
    }

    private static bool HasGoodCoverage(IReadOnlyList<PriceHistoryPointDto> points, int days)
    {
        if (points.Count < MinLocalPoints)
        {
            return false;
        }

        var spanDays = (points[^1].BucketStartUtc - points[0].BucketStartUtc).TotalDays;
        return spanDays >= days * MinLocalCoverageRatio;
    }

    private static ChartResultDto ToChart(string symbol, int days, IReadOnlyList<PriceHistoryPointDto> points)
        => new(
            symbol,
            days,
            points.Select(p => new ChartPointDto(p.BucketStartUtc.ToUnixTimeMilliseconds(), p.ClosePrice)).ToList());
}
