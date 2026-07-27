using Microsoft.EntityFrameworkCore;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.Market;

public sealed class LatestQuoteReader(VistexDbContext dbContext) : ILatestQuoteReader
{
    public async Task<IReadOnlyList<QuoteDto>> GetLatestAsync(
        CancellationToken cancellationToken = default)
    {
        // One row per asset (upserted on refresh) — already "latest", no grouping needed.
        var quotes = await dbContext.PriceQuotes
            .AsNoTracking()
            .Include(q => q.Asset)
            .OrderBy(q => q.Asset.Symbol)
            .ToListAsync(cancellationToken);

        return quotes
            .Select(q => new QuoteDto(
                q.Asset.Symbol,
                q.Asset.Name,
                q.Asset.Type.ToString(),
                q.Price,
                q.Asset.QuoteCurrency,
                q.Change24h,
                q.ChangePercent24h,
                q.Source,
                q.QuotedAt))
            .ToList();
    }
}
