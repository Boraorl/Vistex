using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Models;

namespace Vistex.Application.Market.Services;

/// <summary>No-op history store for the "Testing" environment (no Postgres).</summary>
public sealed class NullPriceHistoryStore : IPriceHistoryStore
{
    public Task<PriceHistoryWriteResult> RecordManyAsync(
        IReadOnlyList<PriceHistoryTick> ticks,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new PriceHistoryWriteResult(0, 0));

    public Task<IReadOnlyList<PriceHistoryPointDto>> GetHistoryAsync(
        string symbol,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<PriceHistoryPointDto>>([]);

    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default)
        => Task.FromResult(0);
}
