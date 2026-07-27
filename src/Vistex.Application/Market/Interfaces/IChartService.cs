using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

/// <summary>
/// Local-first chart composition: Redis cache → local minute-bucket history
/// (if it covers the requested window well enough) → external provider
/// (crypto only, today) → cache whichever result comes back.
/// </summary>
public interface IChartService
{
    Task<ChartResultDto?> GetChartAsync(string symbol, int days, CancellationToken cancellationToken = default);
}
