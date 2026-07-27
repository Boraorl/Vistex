using Microsoft.EntityFrameworkCore;
using Vistex.Application.Market.Interfaces;
using Vistex.Domain.Market;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.Market;

/// <summary>
/// Upserts one row per asset. Refresh cycles overwrite the existing quote instead of
/// appending — keeps <c>price_quotes</c> bounded by catalog size (~asset count), not
/// by how long the API/Worker has been running.
/// </summary>
public sealed class PriceQuoteWriter(VistexDbContext dbContext) : IPriceQuoteWriter
{
    public async Task AddRangeAsync(
        IReadOnlyList<PriceQuote> quotes,
        CancellationToken cancellationToken = default)
    {
        if (quotes.Count == 0)
        {
            return;
        }

        var assetIds = quotes.Select(q => q.AssetId).Distinct().ToList();
        var existingByAssetId = await dbContext.PriceQuotes
            .Where(q => assetIds.Contains(q.AssetId))
            .ToDictionaryAsync(q => q.AssetId, cancellationToken);

        foreach (var quote in quotes)
        {
            if (existingByAssetId.TryGetValue(quote.AssetId, out var existing))
            {
                existing.UpdateQuote(
                    quote.Price,
                    quote.Source,
                    quote.QuotedAt,
                    quote.Change24h,
                    quote.ChangePercent24h);
            }
            else
            {
                dbContext.PriceQuotes.Add(quote);
                // Guard against duplicate AssetIds within the same incoming batch.
                existingByAssetId[quote.AssetId] = quote;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
