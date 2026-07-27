using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

public interface IMarketQuoteNotifier
{
    Task NotifyQuotesUpdatedAsync(
        IReadOnlyList<QuoteDto> quotes,
        CancellationToken cancellationToken = default);
}
