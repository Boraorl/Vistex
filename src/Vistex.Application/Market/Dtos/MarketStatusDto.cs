namespace Vistex.Application.Market.Dtos;

public sealed record MarketStatusDto(
    string Status,
    string Venue,
    DateTimeOffset? NextChangeAt);
