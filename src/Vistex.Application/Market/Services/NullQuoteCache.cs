using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

public sealed class NullQuoteCache : IQuoteCache
{
    public Task<IReadOnlyList<QuoteDto>?> GetAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<QuoteDto>?>(null);

    public Task SetAsync(
        IReadOnlyList<QuoteDto> quotes,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
