namespace Vistex.Application.News.Dtos;

public sealed record NewsProviderHealthDto(
    string ProviderName,
    string Status,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset? LastFailureAt,
    string? LastError,
    int LastItemCount,
    int LastLatencyMs,
    int ConsecutiveFailures);
