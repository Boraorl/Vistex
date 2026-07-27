using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

public interface ILatestQuoteReader
{
    Task<IReadOnlyList<QuoteDto>> GetLatestAsync(CancellationToken cancellationToken = default);
}
