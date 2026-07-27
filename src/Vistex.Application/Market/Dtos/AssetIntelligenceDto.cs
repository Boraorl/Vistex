namespace Vistex.Application.Market.Dtos;

/// <summary>
/// Thin read-model: aggregates existing quote / news / calendar / portfolio signals.
/// Not a new domain graph — countdown stays frontend-only.
/// </summary>
public sealed record AssetIntelligenceDto(
    string Symbol,
    string Name,
    string Type,
    decimal? Price,
    string? QuoteCurrency,
    decimal? ChangePercent24h,
    string? QuoteSource,
    DateTimeOffset? QuotedAt,
    MarketStatusDto Market,
    int NewsCoverage24h,
    int HighImportanceCount24h,
    AssetHighImportanceStoryDto? LatestHighImportance,
    decimal? PortfolioWeightPercent,
    AssetNextCalendarEventDto? NextCalendarEvent);

public sealed record AssetHighImportanceStoryDto(
    Guid Id,
    string Title,
    DateTimeOffset PublishedAt);

public sealed record AssetNextCalendarEventDto(
    string Id,
    string Title,
    DateTimeOffset When,
    string Currency,
    string Impact,
    int Relevance);
