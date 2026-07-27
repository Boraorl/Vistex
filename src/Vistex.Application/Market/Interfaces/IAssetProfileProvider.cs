using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

/// <summary>
/// Lite company fundamentals for equities. Returns null for non-equity symbols
/// or when no profile is available (e.g. missing key, provider error).
/// </summary>
public interface IAssetProfileProvider
{
    Task<AssetProfileDto?> GetProfileAsync(string symbol, CancellationToken cancellationToken = default);
}
