using Microsoft.EntityFrameworkCore;
using Vistex.Application.News.Dtos;
using Vistex.Application.News.Interfaces;
using Vistex.Domain.News;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.News;

public sealed class NewsProviderHealthStore(VistexDbContext dbContext) : INewsProviderHealthStore
{
    public async Task RecordSuccessAsync(
        string providerName,
        int itemCount,
        int latencyMs,
        CancellationToken cancellationToken = default)
    {
        var row = await GetOrCreateAsync(providerName, cancellationToken);
        row.RecordSuccess(itemCount, latencyMs);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordFailureAsync(
        string providerName,
        string error,
        int latencyMs,
        CancellationToken cancellationToken = default)
    {
        var row = await GetOrCreateAsync(providerName, cancellationToken);
        row.RecordFailure(error, latencyMs);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NewsProviderHealthDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.NewsProviderHealth
            .AsNoTracking()
            .OrderBy(x => x.ProviderName)
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => new NewsProviderHealthDto(
                x.ProviderName,
                x.Status,
                x.LastSuccessAt,
                x.LastFailureAt,
                x.LastError,
                x.LastItemCount,
                x.LastLatencyMs,
                x.ConsecutiveFailures))
            .ToList();
    }

    private async Task<NewsProviderHealth> GetOrCreateAsync(
        string providerName,
        CancellationToken cancellationToken)
    {
        var name = providerName.Trim();
        var existing = await dbContext.NewsProviderHealth
            .FirstOrDefaultAsync(x => x.ProviderName == name, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var created = NewsProviderHealth.Create(name);
        dbContext.NewsProviderHealth.Add(created);
        return created;
    }
}
