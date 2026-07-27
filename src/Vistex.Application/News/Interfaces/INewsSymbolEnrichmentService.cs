using Vistex.Application.News.Models;

namespace Vistex.Application.News.Interfaces;

public interface INewsSymbolEnrichmentService
{
    /// <summary>Extract and persist symbols for specific canonical article ids.</summary>
    Task EnrichArticlesAsync(
        IReadOnlyList<Guid> articleIds,
        CancellationToken cancellationToken = default);

    /// <summary>Backfill symbols for recent canonical articles that have none yet.</summary>
    Task EnrichPendingAsync(
        int take = 80,
        CancellationToken cancellationToken = default);
}
