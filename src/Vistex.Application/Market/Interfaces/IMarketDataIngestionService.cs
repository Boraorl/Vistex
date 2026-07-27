namespace Vistex.Application.Market.Interfaces;

public interface IMarketDataIngestionService
{
    Task<MarketIngestionResult> IngestAsync(CancellationToken cancellationToken = default);

    Task<MarketIngestionResult> IngestProvidersAsync(
        IReadOnlyCollection<string> providerNamePrefixes,
        CancellationToken cancellationToken = default);
}

public sealed record MarketIngestionResult(
    int QuotesPersisted,
    IReadOnlyList<string> ProviderErrors);
