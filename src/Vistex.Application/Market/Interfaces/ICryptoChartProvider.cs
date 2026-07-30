using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

/// <summary>
/// Historical price series for crypto assets (via CoinGecko market_chart).
/// Returns null when the symbol isn't a known crypto pair.
/// </summary>
public interface ICryptoChartProvider
{
    Task<ChartResultDto?> GetChartAsync(string symbol, int days, CancellationToken cancellationToken = default);
}
