using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

/// <summary>Cache-aside layer in front of chart composition (Redis in production).</summary>
public interface IChartCache
{
    Task<ChartResultDto?> GetAsync(string symbol, int days, CancellationToken cancellationToken = default);

    Task SetAsync(
        string symbol,
        int days,
        ChartResultDto chart,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default);
}
