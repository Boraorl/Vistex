using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;

namespace Vistex.Application.Market.Services;

/// <summary>
/// Chart composition: Redis → good local history → crypto → Yahoo market history → sparse local.
/// External history hits are written back into local history. Providers never fabricate points.
/// </summary>
public sealed class ChartService(
    IChartCache chartCache,
    IPriceHistoryStore historyStore,
    ICryptoChartProvider cryptoChartProvider,
    IMarketHistoryChartProvider marketHistoryChartProvider,
    ILogger<ChartService> logger) : IChartService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    // Local history is preferred only once it covers a meaningful chunk of the window.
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

        var crypto = await cryptoChartProvider.GetChartAsync(upper, days, cancellationToken);
        if (crypto is not null)
        {
            logger.LogInformation(
                "[Chart] Crypto Provider {Symbol} {Days}d ({Count} points)", upper, days, crypto.Points.Count);
            await chartCache.SetAsync(upper, days, crypto, CacheTtl, cancellationToken);
            return crypto;
        }

        var market = await marketHistoryChartProvider.GetChartAsync(upper, days, cancellationToken);
        if (market is not null)
        {
            logger.LogInformation(
                "[Chart] Market History {Symbol} {Days}d ({Count} points)", upper, days, market.Points.Count);
            await SeedLocalHistoryAsync(upper, market, cancellationToken);
            await chartCache.SetAsync(upper, days, market, CacheTtl, cancellationToken);
            return market;
        }

        if (localPoints.Count > 0)
        {
            // Sparse real local data beats fabricating a series.
            logger.LogInformation(
                "[Chart] Local History (sparse) {Symbol} {Days}d ({Count} points)", upper, days, localPoints.Count);
            var chart = ToChart(upper, days, localPoints);
            await chartCache.SetAsync(upper, days, chart, CacheTtl, cancellationToken);
            return chart;
        }

        logger.LogInformation("[Chart] Unavailable {Symbol} {Days}d", upper, days);
        return null;
    }

    private async Task SeedLocalHistoryAsync(
        string symbol,
        ChartResultDto chart,
        CancellationToken cancellationToken)
    {
        try
        {
            var ticks = chart.Points
                .Where(p => p.Price > 0)
                .Select(p => new PriceHistoryTick(
                    symbol,
                    p.Price,
                    DateTimeOffset.FromUnixTimeMilliseconds(p.TimestampMs)))
                .ToList();

            if (ticks.Count == 0)
            {
                return;
            }

            var result = await historyStore.RecordManyAsync(ticks, cancellationToken);
            logger.LogInformation(
                "[Chart] Seeded local history {Symbol} (+{Created}/~{Updated})",
                symbol,
                result.BucketsCreated,
                result.BucketsUpdated);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "[Chart] Failed to seed local history for {Symbol}", symbol);
        }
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
