using Vistex.Application.Portfolio.Dtos;

namespace Vistex.Application.Portfolio.Interfaces;

public interface IPortfolioPerformanceService
{
    /// <summary>
    /// Replays the transaction ledger against local historical prices/FX to produce a
    /// portfolio value time series. <paramref name="range"/> is one of "1d", "7d", "30d",
    /// "all" (case-insensitive).
    /// </summary>
    Task<PortfolioPerformanceDto> GetPerformanceAsync(
        string range,
        string? baseCurrency = null,
        CancellationToken cancellationToken = default);
}
