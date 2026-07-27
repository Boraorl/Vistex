namespace Vistex.Application.Market.Dtos;

public sealed record QuoteDto(
    string Symbol,
    string Name,
    string Type,
    decimal Price,
    string QuoteCurrency,
    decimal? Change24h,
    decimal? ChangePercent24h,
    string Source,
    DateTimeOffset QuotedAt);
