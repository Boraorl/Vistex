namespace Vistex.Application.Market.Dtos;

public sealed record ChartPointDto(long TimestampMs, decimal Price);

public sealed record ChartResultDto(string Symbol, int Days, IReadOnlyList<ChartPointDto> Points);
