using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;

namespace Vistex.Application.Market.Services;

public sealed class PriceHistoryRecorder(
    IPriceHistoryStore store,
    ILogger<PriceHistoryRecorder> logger) : IPriceHistoryRecorder
{
    public async Task RecordAsync(IReadOnlyList<QuoteDto> quotes, CancellationToken cancellationToken = default)
    {
        if (quotes.Count == 0)
        {
            return;
        }

        var ticks = quotes
            .Where(q => q.Price > 0)
            .Select(q => new PriceHistoryTick(q.Symbol, q.Price, q.QuotedAt))
            .ToList();

        if (ticks.Count == 0)
        {
            return;
        }

        var result = await store.RecordManyAsync(ticks, cancellationToken);

        if (result.BucketsCreated > 0)
        {
            logger.LogInformation("[History] Created {Count} new 1-minute bucket(s)", result.BucketsCreated);
        }

        if (result.BucketsUpdated > 0)
        {
            logger.LogDebug("[History] Updated {Count} existing bucket(s)", result.BucketsUpdated);
        }
    }
}
