using Microsoft.EntityFrameworkCore;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;
using Vistex.Domain.Market;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.Market;

/// <summary>
/// EF-backed 1-minute close-price bucket store. One row per (symbol, minute);
/// a tick landing in an already-recorded minute overwrites that bucket's close
/// instead of appending — keeps the table bounded by (symbols × elapsed minutes)
/// rather than by how chatty ingestion is.
/// </summary>
public sealed class PriceHistoryStore(VistexDbContext dbContext) : IPriceHistoryStore
{
    public async Task<PriceHistoryWriteResult> RecordManyAsync(
        IReadOnlyList<PriceHistoryTick> ticks,
        CancellationToken cancellationToken = default)
    {
        var validTicks = ticks.Where(t => t.Price > 0 && !string.IsNullOrWhiteSpace(t.Symbol)).ToList();
        if (validTicks.Count == 0)
        {
            return new PriceHistoryWriteResult(0, 0);
        }

        // Last tick wins per (symbol, minute) — that's literally what "close of the minute" means.
        var buckets = validTicks
            .Select(t => new
            {
                Symbol = t.Symbol.Trim().ToUpperInvariant(),
                BucketStartUtc = FloorToMinute(t.QuotedAt),
                t.Price,
                t.QuotedAt
            })
            .GroupBy(t => (t.Symbol, t.BucketStartUtc))
            .Select(g => g.OrderByDescending(t => t.QuotedAt).First())
            .ToList();

        var symbols = buckets.Select(b => b.Symbol).Distinct().ToList();
        var minBucket = buckets.Min(b => b.BucketStartUtc);
        var maxBucket = buckets.Max(b => b.BucketStartUtc);

        var existing = await dbContext.PriceHistoryPoints
            .Where(p => symbols.Contains(p.Symbol) && p.BucketStartUtc >= minBucket && p.BucketStartUtc <= maxBucket)
            .ToListAsync(cancellationToken);
        var existingByKey = existing.ToDictionary(p => (p.Symbol, p.BucketStartUtc));

        var created = 0;
        var updated = 0;

        foreach (var bucket in buckets)
        {
            var key = (bucket.Symbol, bucket.BucketStartUtc);
            if (existingByKey.TryGetValue(key, out var point))
            {
                point.UpdateClose(bucket.Price);
                updated++;
            }
            else
            {
                var newPoint = PriceHistoryPoint.Create(bucket.Symbol, bucket.BucketStartUtc, bucket.Price);
                dbContext.PriceHistoryPoints.Add(newPoint);
                existingByKey[key] = newPoint;
                created++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new PriceHistoryWriteResult(created, updated);
    }

    public async Task<IReadOnlyList<PriceHistoryPointDto>> GetHistoryAsync(
        string symbol,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        var upper = symbol.Trim().ToUpperInvariant();

        return await dbContext.PriceHistoryPoints
            .AsNoTracking()
            .Where(p => p.Symbol == upper && p.BucketStartUtc >= fromUtc && p.BucketStartUtc <= toUtc)
            .OrderBy(p => p.BucketStartUtc)
            .Select(p => new PriceHistoryPointDto(p.BucketStartUtc, p.ClosePrice))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> DeleteOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default)
    {
        // A plain load + RemoveRange (vs. ExecuteDeleteAsync) trades a little efficiency for
        // portability across providers; at 90-day/1-minute-bucket scale this is still cheap,
        // and it keeps the retention job's behavior testable without a live Postgres instance.
        var stale = await dbContext.PriceHistoryPoints
            .Where(p => p.BucketStartUtc < cutoffUtc)
            .ToListAsync(cancellationToken);

        if (stale.Count == 0)
        {
            return 0;
        }

        dbContext.PriceHistoryPoints.RemoveRange(stale);
        await dbContext.SaveChangesAsync(cancellationToken);
        return stale.Count;
    }

    private static DateTimeOffset FloorToMinute(DateTimeOffset value)
        => new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Offset);
}
