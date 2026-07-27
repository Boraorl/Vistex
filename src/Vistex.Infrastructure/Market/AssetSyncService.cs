using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Market.Interfaces;
using Vistex.Domain.Market;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.Market;

public sealed class AssetSyncService(
    VistexDbContext dbContext,
    ILogger<AssetSyncService> logger) : IAssetSyncService
{
    public async Task<IReadOnlyDictionary<string, Asset>> EnsureCatalogAssetsAsync(
        CancellationToken cancellationToken = default)
    {
        // Parallel ingestion channels can race on first catalog expand — retry briefly.
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            try
            {
                return await SyncOnceAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (attempt < 4)
            {
                logger.LogWarning(ex, "Asset sync conflict (attempt {Attempt}); retrying", attempt);
                dbContext.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), cancellationToken);
            }
        }

        return await SyncOnceAsync(cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, Asset>> SyncOnceAsync(
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.Assets
            .ToDictionaryAsync(x => x.Symbol, cancellationToken);

        var added = false;
        foreach (var definition in AssetCatalog.All)
        {
            if (existing.ContainsKey(definition.Symbol))
            {
                continue;
            }

            var asset = Asset.Create(
                definition.Symbol,
                definition.Name,
                definition.Type,
                definition.BaseCurrency,
                definition.QuoteCurrency);

            dbContext.Assets.Add(asset);
            existing[definition.Symbol] = asset;
            added = true;
        }

        if (added)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return existing;
    }
}
