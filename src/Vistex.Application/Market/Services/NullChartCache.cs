using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

/// <summary>No-op chart cache for the "Testing" environment (no Redis).</summary>
public sealed class NullChartCache : IChartCache
{
    public Task<ChartResultDto?> GetAsync(string symbol, int days, CancellationToken cancellationToken = default)
        => Task.FromResult<ChartResultDto?>(null);

    public Task SetAsync(
        string symbol,
        int days,
        ChartResultDto chart,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
