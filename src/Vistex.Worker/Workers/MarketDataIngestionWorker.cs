using Microsoft.Extensions.Options;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Options;
using Vistex.Infrastructure.Options;

namespace Vistex.Worker.Workers;

/// <summary>
/// Same channel cadence as the API refresh worker so Twelve Data stays under 800 credits/day.
/// Prefer running the API host for live dashboards; this worker is for standalone ingestion.
/// </summary>
public sealed class MarketDataIngestionWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MarketDataOptions> options,
    IOptions<FinnhubOptions> finnhubOptions,
    IOptions<TwelveDataOptions> twelveDataOptions,
    ILogger<MarketDataIngestionWorker> logger) : BackgroundService
{
    private static readonly string[] CryptoPrefixes = ["coingecko"];
    private static readonly string[] FinnhubPrefixes = ["finnhub"];
    private static readonly string[] ForexPrefixes = ["twelvedata:forex"];
    private static readonly string[] CommodityPrefixes = ["twelvedata:commodities"];
    private static readonly string[] BistPrefixes = ["twelvedata:bist"];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Market data ingestion worker started (channel-aware)");

        var opts = options.Value;
        var twelve = twelveDataOptions.Value;

        var cryptoInterval = TimeSpan.FromSeconds(Math.Max(10, opts.CryptoIntervalSeconds));
        var finnhubInterval = TimeSpan.FromSeconds(
            Math.Max(60, finnhubOptions.Value.RestIngestionIntervalSeconds));
        var forexInterval = TimeSpan.FromSeconds(Math.Max(600, twelve.ForexIntervalSeconds));
        var commodityInterval = TimeSpan.FromSeconds(Math.Max(600, twelve.CommodityIntervalSeconds));
        var bistInterval = TimeSpan.FromSeconds(Math.Max(600, twelve.BistIntervalSeconds));

        var cryptoNext = DateTimeOffset.MinValue;
        var commodityNext = DateTimeOffset.MinValue;
        var bistNext = DateTimeOffset.MinValue;
        var forexNext = DateTimeOffset.MinValue;
        var finnhubNext = DateTimeOffset.MinValue;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            var now = DateTimeOffset.UtcNow;

            if (now >= cryptoNext)
            {
                await RunChannelAsync("crypto", CryptoPrefixes, stoppingToken);
                cryptoNext = DateTimeOffset.UtcNow + cryptoInterval;
            }

            if (now >= commodityNext)
            {
                await RunChannelAsync("commodities", CommodityPrefixes, stoppingToken);
                commodityNext = DateTimeOffset.UtcNow + commodityInterval;
            }

            if (now >= bistNext)
            {
                await RunChannelAsync("bist", BistPrefixes, stoppingToken);
                bistNext = DateTimeOffset.UtcNow + bistInterval;
            }

            if (now >= finnhubNext)
            {
                await RunChannelAsync("finnhub", FinnhubPrefixes, stoppingToken);
                finnhubNext = DateTimeOffset.UtcNow + finnhubInterval;
            }

            if (now >= forexNext)
            {
                await RunChannelAsync("forex", ForexPrefixes, stoppingToken);
                forexNext = DateTimeOffset.UtcNow + forexInterval;
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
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
                "Market {Channel} persisted {Count} quotes",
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
            logger.LogError(ex, "Market {Channel} ingestion failed", channel);
        }
    }
}
