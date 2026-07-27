using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

public interface IQuoteCache
{
    Task<IReadOnlyList<QuoteDto>?> GetAsync(CancellationToken cancellationToken = default);

    Task SetAsync(
        IReadOnlyList<QuoteDto> quotes,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default);
}
