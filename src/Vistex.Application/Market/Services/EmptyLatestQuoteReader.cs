using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

public sealed class EmptyLatestQuoteReader : ILatestQuoteReader
{
    public Task<IReadOnlyList<QuoteDto>> GetLatestAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<QuoteDto>>([]);
}
