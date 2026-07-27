using Vistex.Domain.Market;

namespace Vistex.Application.Market.Interfaces;

public interface IAssetSyncService
{
    Task<IReadOnlyDictionary<string, Asset>> EnsureCatalogAssetsAsync(
        CancellationToken cancellationToken = default);
}
