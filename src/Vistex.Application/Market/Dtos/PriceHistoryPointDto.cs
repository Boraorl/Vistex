namespace Vistex.Application.Market.Dtos;

public sealed record PriceHistoryPointDto(DateTimeOffset BucketStartUtc, decimal ClosePrice);
