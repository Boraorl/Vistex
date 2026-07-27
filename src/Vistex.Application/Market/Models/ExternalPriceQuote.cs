namespace Vistex.Application.Market.Models;

public sealed record ExternalPriceQuote(
    string Symbol,
    decimal Price,
    DateTimeOffset QuotedAt,
    string Source,
    decimal? Change24h = null,
    decimal? ChangePercent24h = null);
