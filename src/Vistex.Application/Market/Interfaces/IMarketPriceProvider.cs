using Vistex.Application.Market.Models;

namespace Vistex.Application.Market.Interfaces;

public interface IMarketPriceProvider
{
    string Name { get; }

    Task<IReadOnlyList<ExternalPriceQuote>> FetchAsync(CancellationToken cancellationToken = default);
}
