using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

/// <summary>No-op market history chart provider for the "Testing" environment (no HTTP).</summary>
public sealed class NullMarketHistoryChartProvider : IMarketHistoryChartProvider
{
    public Task<ChartResultDto?> GetChartAsync(
        string symbol,
        int days,
        CancellationToken cancellationToken = default)
        => Task.FromResult<ChartResultDto?>(null);
}
