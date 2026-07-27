namespace Vistex.Application.News.Models;

public sealed record SymbolExtractionHit(
    string Symbol,
    decimal Confidence,
    string MatchType);

public sealed record SymbolCatalogEntry(
    string Symbol,
    string Name,
    IReadOnlyList<string> Aliases);
