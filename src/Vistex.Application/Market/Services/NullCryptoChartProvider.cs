using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

/// <summary>No-op crypto chart provider for the "Testing" environment (no HTTP).</summary>
public sealed class NullCryptoChartProvider : ICryptoChartProvider
{
    public Task<ChartResultDto?> GetChartAsync(
        string symbol,
        int days,
        CancellationToken cancellationToken = default)
        => Task.FromResult<ChartResultDto?>(null);
}
