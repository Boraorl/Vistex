using Microsoft.EntityFrameworkCore;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Domain.Portfolio;
using Vistex.Infrastructure.Persistence;

namespace Vistex.Infrastructure.Portfolio;

public sealed class PortfolioTransactionStore(VistexDbContext dbContext) : IPortfolioTransactionStore
{
    public async Task<IReadOnlyList<PortfolioTransaction>> GetAllAsync(
        CancellationToken cancellationToken = default)
        => await dbContext.PortfolioTransactions
            .AsNoTracking()
            .Include(t => t.Asset)
            .OrderBy(t => t.ExecutedAt)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(PortfolioTransaction transaction, CancellationToken cancellationToken = default)
    {
        dbContext.PortfolioTransactions.Add(transaction);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.PortfolioTransactions.FindAsync([id], cancellationToken);
        if (existing is null)
        {
            return false;
        }

        dbContext.PortfolioTransactions.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
