using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

public interface IQuoteService
{
    Task<IReadOnlyList<QuoteDto>> GetLatestQuotesAsync(CancellationToken cancellationToken = default);
}
