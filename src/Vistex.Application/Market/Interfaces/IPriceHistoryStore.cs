using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Models;

namespace Vistex.Application.Market.Interfaces;

/// <summary>
/// Persistence for 1-minute close-price buckets — the "local historical cache".
/// Deliberately narrow (record / read / retire); chart composition and the
/// local-vs-provider fallback strategy live in <see cref="IChartService"/>.
/// </summary>
public interface IPriceHistoryStore
{
    Task<PriceHistoryWriteResult> RecordManyAsync(
        IReadOnlyList<PriceHistoryTick> ticks,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PriceHistoryPointDto>> GetHistoryAsync(
        string symbol,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes buckets older than <paramref name="cutoffUtc"/>. Returns rows deleted.</summary>
    Task<int> DeleteOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default);
}
