using Microsoft.Extensions.Options;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Options;
using Vistex.Infrastructure.Options;

namespace Vistex.Api.Workers;

/// <summary>
/// Channel refresh intervals:
/// Finnhub equities, CoinGecko crypto, Twelve Data forex/commodities/BIST (credit-budgeted).
/// </summary>
public sealed class MarketDataRefreshWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MarketDataOptions> options,
    IOptions<FinnhubOptions> finnhubOptions,
    IOptions<TwelveDataOptions> twelveDataOptions,
    ILogger<MarketDataRefreshWorker> logger) : BackgroundService
{
    private static readonly string[] CryptoPrefixes = ["coingecko"];
    private static readonly string[] FinnhubPrefixes = ["finnhub"];
    private static readonly string[] ForexPrefixes = ["twelvedata:forex"];
    private static readonly string[] CommodityPrefixes = ["twelvedata:commodities"];
    private static readonly string[] BistPrefixes = ["twelvedata:bist"];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = options.Value;
        var twelve = twelveDataOptions.Value;

        var cryptoInterval = TimeSpan.FromSeconds(Math.Max(10, opts.CryptoIntervalSeconds));
        var finnhubInterval = TimeSpan.FromSeconds(
            Math.Max(60, finnhubOptions.Value.RestIngestionIntervalSeconds));
        var forexInterval = TimeSpan.FromSeconds(Math.Max(600, twelve.ForexIntervalSeconds));
        var commodityInterval = TimeSpan.FromSeconds(Math.Max(600, twelve.CommodityIntervalSeconds));
        var bistInterval = TimeSpan.FromSeconds(Math.Max(600, twelve.BistIntervalSeconds));

        logger.LogInformation(
            "Twelve Data plan: forex {ForexSec}s (~{ForexCr:F0} cr/day), commodities {CmdSec}s (~{CmdCr:F0}), bist {BistSec}s (~{BistCr:F0}), budget {Budget}",
            twelve.ForexIntervalSeconds,
            30.0 * 86400 / Math.Max(1, twelve.ForexIntervalSeconds),
            twelve.CommodityIntervalSeconds,
            15.0 * 86400 / Math.Max(1, twelve.CommodityIntervalSeconds),
            twelve.BistIntervalSeconds,
            30.0 * 86400 / Math.Max(1, twelve.BistIntervalSeconds),
            twelve.DailyCreditBudget);

        var cryptoNext = DateTimeOffset.MinValue;
        var commodityNext = DateTimeOffset.MinValue;
        var bistNext = DateTimeOffset.MinValue;
        var forexNext = DateTimeOffset.MinValue;
        var finnhubNext = DateTimeOffset.MinValue;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            var now = DateTimeOffset.UtcNow;

            // Crypto + Finnhub can run in parallel; Twelve Data channels stay sequential
            // so we don't pile 3 large quote pulls onto the same Basic-tier key/timeout.
            var fast = new List<Task>(2);

            if (now >= cryptoNext)
            {
                fast.Add(RunThenScheduleAsync(
                    "crypto",
                    CryptoPrefixes,
                    () => cryptoNext = DateTimeOffset.UtcNow + cryptoInterval,
                    stoppingToken));
            }

            if (now >= finnhubNext)
            {
                fast.Add(RunThenScheduleAsync(
                    "finnhub",
                    FinnhubPrefixes,
                    () => finnhubNext = DateTimeOffset.UtcNow + finnhubInterval,
                    stoppingToken));
            }

            if (fast.Count > 0)
            {
                await Task.WhenAll(fast);
            }

            if (now >= commodityNext)
            {
                await RunThenScheduleAsync(
                    "commodities",
                    CommodityPrefixes,
                    () => commodityNext = DateTimeOffset.UtcNow + commodityInterval,
                    stoppingToken);
            }

            if (now >= bistNext)
            {
                await RunThenScheduleAsync(
                    "bist",
                    BistPrefixes,
                    () => bistNext = DateTimeOffset.UtcNow + bistInterval,
                    stoppingToken);
            }

            if (now >= forexNext)
            {
                await RunThenScheduleAsync(
                    "forex",
                    ForexPrefixes,
                    () => forexNext = DateTimeOffset.UtcNow + forexInterval,
                    stoppingToken);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunThenScheduleAsync(
        string channel,
        IReadOnlyCollection<string> prefixes,
        Action scheduleNext,
        CancellationToken stoppingToken)
    {
        try
        {
            await RunChannelAsync(channel, prefixes, stoppingToken);
        }
        finally
        {
            scheduleNext();
        }
    }

    private async Task RunChannelAsync(
        string channel,
        IReadOnlyCollection<string> prefixes,
        CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var ingestion = scope.ServiceProvider.GetRequiredService<IMarketDataIngestionService>();
            var result = await ingestion.IngestProvidersAsync(prefixes, stoppingToken);

            logger.LogInformation(
                "Market {Channel} refresh persisted {Count} quotes",
                channel,
                result.QuotesPersisted);

            foreach (var error in result.ProviderErrors)
            {
                logger.LogWarning("Market {Channel} provider error: {Error}", channel, error);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Market {Channel} refresh cycle failed", channel);
        }
    }
}
