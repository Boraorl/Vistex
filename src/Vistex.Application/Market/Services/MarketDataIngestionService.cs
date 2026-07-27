using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Application.Market.Options;
using Vistex.Domain.Market;

namespace Vistex.Application.Market.Services;

public sealed class MarketDataIngestionService(
    IEnumerable<IMarketPriceProvider> providers,
    IAssetSyncService assetSyncService,
    IPriceQuoteWriter priceQuoteWriter,
    IQuoteCache quoteCache,
    ILatestQuoteReader latestQuoteReader,
    IMarketQuoteNotifier quoteNotifier,
    IPriceHistoryRecorder priceHistoryRecorder,
    IOptions<MarketDataOptions> options,
    ILogger<MarketDataIngestionService> logger) : IMarketDataIngestionService
{
    public Task<MarketIngestionResult> IngestAsync(CancellationToken cancellationToken = default)
        => IngestProvidersAsync([], cancellationToken);

    public async Task<MarketIngestionResult> IngestProvidersAsync(
        IReadOnlyCollection<string> providerNamePrefixes,
        CancellationToken cancellationToken = default)
    {
        var assetsBySymbol = await assetSyncService.EnsureCatalogAssetsAsync(cancellationToken);
        var providerErrors = new List<string>();
        var fetchedQuotes = new List<ExternalPriceQuote>();

        var selectedProviders = providers
            .Where(p =>
                providerNamePrefixes.Count == 0
                || providerNamePrefixes.Any(prefix =>
                    p.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var provider in selectedProviders)
        {
            try
            {
                var quotes = await provider.FetchAsync(cancellationToken);
                fetchedQuotes.AddRange(quotes);
                logger.LogInformation(
                    "Provider {Provider} returned {Count} quotes",
                    provider.Name,
                    quotes.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                providerErrors.Add($"{provider.Name}: {ex.Message}");
                logger.LogError(ex, "Provider {Provider} failed", provider.Name);
            }
        }

        var entities = new List<PriceQuote>();
        var dtoList = new List<QuoteDto>();

        foreach (var quote in fetchedQuotes)
        {
            if (!assetsBySymbol.TryGetValue(quote.Symbol, out var asset))
            {
                logger.LogWarning("Skipping unknown symbol {Symbol} from {Source}", quote.Symbol, quote.Source);
                continue;
            }

            entities.Add(PriceQuote.Create(
                asset.Id,
                quote.Price,
                quote.Source,
                quote.QuotedAt,
                quote.Change24h,
                quote.ChangePercent24h));

            dtoList.Add(new QuoteDto(
                asset.Symbol,
                asset.Name,
                asset.Type.ToString(),
                quote.Price,
                asset.QuoteCurrency,
                quote.Change24h,
                quote.ChangePercent24h,
                quote.Source,
                quote.QuotedAt));
        }

        if (entities.Count > 0)
        {
            await priceQuoteWriter.AddRangeAsync(entities, cancellationToken);

            // Feeds the local 1-minute chart history — decoupled behind an interface so
            // ingestion doesn't know or care how (or whether) buckets get persisted.
            await priceHistoryRecorder.RecordAsync(dtoList, cancellationToken);

            // Merge into full latest cache so partial channel refreshes don't wipe other assets.
            // If Redis TTL expired, hydrate from DB first — otherwise a single channel would
            // overwrite the cache with a partial list and SignalR would flicker empty sections.
            var existing = await quoteCache.GetAsync(cancellationToken);
            if (existing is not { Count: > 0 })
            {
                existing = await latestQuoteReader.GetLatestAsync(cancellationToken);
            }

            var merged = existing
                .Where(q => dtoList.All(n => !string.Equals(n.Symbol, q.Symbol, StringComparison.OrdinalIgnoreCase)))
                .Concat(dtoList)
                .OrderBy(q => q.Type)
                .ThenBy(q => q.Symbol)
                .ToList();

            var ttl = TimeSpan.FromSeconds(Math.Max(120, options.Value.QuoteCacheSeconds));
            await quoteCache.SetAsync(merged, ttl, cancellationToken);
            await quoteNotifier.NotifyQuotesUpdatedAsync(merged, cancellationToken);
        }

        return new MarketIngestionResult(entities.Count, providerErrors);
    }
}
