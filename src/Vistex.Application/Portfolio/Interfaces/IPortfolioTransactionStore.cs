using Vistex.Domain.Portfolio;

namespace Vistex.Application.Portfolio.Interfaces;

public interface IPortfolioTransactionStore
{
    /// <summary>All transactions with their Asset navigation loaded, oldest first.</summary>
    Task<IReadOnlyList<PortfolioTransaction>> GetAllAsync(CancellationToken cancellationToken = default);

    Task AddAsync(PortfolioTransaction transaction, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
