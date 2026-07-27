using Vistex.Application.Portfolio.Interfaces;
using Vistex.Domain.Portfolio;

namespace Vistex.Application.Portfolio.Services;

public sealed class NullPortfolioTransactionStore : IPortfolioTransactionStore
{
    public Task<IReadOnlyList<PortfolioTransaction>> GetAllAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<PortfolioTransaction>>([]);

    public Task AddAsync(PortfolioTransaction transaction, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(false);
}
