using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;

namespace Vistex.Application.Market.Services;

/// <summary>Testing stub.</summary>
public sealed class NullAssetProfileProvider : IAssetProfileProvider
{
    public Task<AssetProfileDto?> GetProfileAsync(string symbol, CancellationToken cancellationToken = default)
        => Task.FromResult<AssetProfileDto?>(null);
}
