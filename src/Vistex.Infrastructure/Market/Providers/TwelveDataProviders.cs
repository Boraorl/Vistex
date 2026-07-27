using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Infrastructure.Options;

namespace Vistex.Infrastructure.Market.Providers;

public sealed class TwelveDataForexProvider(
    HttpClient httpClient,
    IOptions<TwelveDataOptions> options,
    ILogger<TwelveDataForexProvider> logger) : IMarketPriceProvider
{
    public string Name => "twelvedata:forex";

    public Task<IReadOnlyList<ExternalPriceQuote>> FetchAsync(CancellationToken cancellationToken = default)
        => TwelveDataQuoteClient.FetchQuotesAsync(
            httpClient,
            options,
            TwelveDataSymbolMaps.ForexFromCatalog(),
            Name,
            logger,
            cancellationToken);
}

public sealed class TwelveDataBistProvider(
    HttpClient httpClient,
    IOptions<TwelveDataOptions> options,
    ILogger<TwelveDataBistProvider> logger) : IMarketPriceProvider
{
    public string Name => "twelvedata:bist";

    public Task<IReadOnlyList<ExternalPriceQuote>> FetchAsync(CancellationToken cancellationToken = default)
        => TwelveDataQuoteClient.FetchQuotesAsync(
            httpClient,
            options,
            TwelveDataSymbolMaps.BistFromCatalog(),
            Name,
            logger,
            cancellationToken);
}

public sealed class TwelveDataCommodityProvider(
    HttpClient httpClient,
    IOptions<TwelveDataOptions> options,
    ILogger<TwelveDataCommodityProvider> logger) : IMarketPriceProvider
{
    public string Name => "twelvedata:commodities";

    public Task<IReadOnlyList<ExternalPriceQuote>> FetchAsync(CancellationToken cancellationToken = default)
        => TwelveDataQuoteClient.FetchQuotesAsync(
            httpClient,
            options,
            TwelveDataSymbolMaps.Commodities,
            Name,
            logger,
            cancellationToken);
}
