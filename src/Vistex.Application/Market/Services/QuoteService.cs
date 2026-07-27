using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

public sealed class QuoteService(
    IQuoteCache quoteCache,
    ILatestQuoteReader latestQuoteReader,
    ILogger<QuoteService> logger) : IQuoteService
{
    public async Task<IReadOnlyList<QuoteDto>> GetLatestQuotesAsync(
        CancellationToken cancellationToken = default)
    {
        var cached = await quoteCache.GetAsync(cancellationToken);
        if (cached is { Count: > 0 })
        {
            return cached;
        }

        var fromStore = await latestQuoteReader.GetLatestAsync(cancellationToken);
        if (fromStore.Count == 0)
        {
            logger.LogWarning("No market quotes available yet. Run the Worker to ingest live data.");
        }

        return fromStore;
    }
}
