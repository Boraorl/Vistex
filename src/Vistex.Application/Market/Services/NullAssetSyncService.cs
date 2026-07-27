using Vistex.Application.Market.Interfaces;
using Vistex.Domain.Market;

namespace Vistex.Application.Market.Services;

public sealed class NullAssetSyncService : IAssetSyncService
{
    public Task<IReadOnlyDictionary<string, Asset>> EnsureCatalogAssetsAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<string, Asset>>(
            new Dictionary<string, Asset>(StringComparer.OrdinalIgnoreCase));
}
