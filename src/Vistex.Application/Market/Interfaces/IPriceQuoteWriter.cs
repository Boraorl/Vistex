using Vistex.Domain.Market;

namespace Vistex.Application.Market.Interfaces;

public interface IPriceQuoteWriter
{
    Task AddRangeAsync(IReadOnlyList<PriceQuote> quotes, CancellationToken cancellationToken = default);
}
