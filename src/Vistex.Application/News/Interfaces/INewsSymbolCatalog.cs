using Vistex.Application.News.Models;

namespace Vistex.Application.News.Interfaces;

public interface INewsSymbolExtractor
{
    Task<IReadOnlyList<SymbolExtractionHit>> ExtractAsync(
        string title,
        string? summary,
        CancellationToken cancellationToken = default);
}

public interface INewsSymbolCatalog
{
    Task<IReadOnlyList<SymbolCatalogEntry>> GetEntriesAsync(
        CancellationToken cancellationToken = default);
}
