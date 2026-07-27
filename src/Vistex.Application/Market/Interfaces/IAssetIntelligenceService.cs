using Vistex.Application.Market.Dtos;

namespace Vistex.Application.Market.Interfaces;

public interface IAssetIntelligenceService
{
    Task<AssetIntelligenceDto?> GetAsync(string symbol, CancellationToken cancellationToken = default);
}
