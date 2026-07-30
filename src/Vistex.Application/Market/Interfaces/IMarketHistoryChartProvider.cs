using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

/// <summary>
/// Historical price series for non-crypto catalog assets (Yahoo Finance closes).
/// Returns null when the symbol has no trusted Yahoo series — never fabricates points.
/// </summary>
public interface IMarketHistoryChartProvider
{
    Task<ChartResultDto?> GetChartAsync(string symbol, int days, CancellationToken cancellationToken = default);
}
