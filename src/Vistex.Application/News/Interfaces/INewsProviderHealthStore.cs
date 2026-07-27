using Vistex.Application.News.Dtos;

namespace Vistex.Application.News.Interfaces;

public interface INewsProviderHealthStore
{
    Task RecordSuccessAsync(
        string providerName,
        int itemCount,
        int latencyMs,
        CancellationToken cancellationToken = default);

    Task RecordFailureAsync(
        string providerName,
        string error,
        int latencyMs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NewsProviderHealthDto>> GetAllAsync(
        CancellationToken cancellationToken = default);
}
