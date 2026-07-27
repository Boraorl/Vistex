using Microsoft.EntityFrameworkCore;
using Vistex.Domain.Market;
using Vistex.Domain.News;
using Vistex.Domain.Portfolio;

namespace Vistex.Infrastructure.Persistence;

public sealed class VistexDbContext : DbContext
{
    public VistexDbContext(DbContextOptions<VistexDbContext> options)
        : base(options)
    {
    }

    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<PriceQuote> PriceQuotes => Set<PriceQuote>();
    public DbSet<PriceHistoryPoint> PriceHistoryPoints => Set<PriceHistoryPoint>();
    public DbSet<NewsArticle> NewsArticles => Set<NewsArticle>();
    public DbSet<NewsArticleSymbol> NewsArticleSymbols => Set<NewsArticleSymbol>();
    public DbSet<NewsProviderHealth> NewsProviderHealth => Set<NewsProviderHealth>();
    public DbSet<PortfolioTransaction> PortfolioTransactions => Set<PortfolioTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VistexDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
