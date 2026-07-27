using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

/// <summary>
/// Thin façade that ingestion/streaming hooks call after persisting live
/// quotes. Keeps history recording decoupled from ingestion's own domain
/// logic — the caller just hands over fresh prices; bucketing, upsert
/// semantics, and logging live behind this interface.
/// </summary>
public interface IPriceHistoryRecorder
{
    Task RecordAsync(IReadOnlyList<QuoteDto> quotes, CancellationToken cancellationToken = default);
}
