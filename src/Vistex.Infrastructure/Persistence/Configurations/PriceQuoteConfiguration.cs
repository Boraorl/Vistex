using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.Market;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class PriceQuoteConfiguration : IEntityTypeConfiguration<PriceQuote>
{
    public void Configure(EntityTypeBuilder<PriceQuote> builder)
    {
        builder.ToTable("price_quotes");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Price)
            .HasPrecision(18, 8);

        builder.Property(x => x.Change24h)
            .HasPrecision(18, 8);

        builder.Property(x => x.ChangePercent24h)
            .HasPrecision(18, 4);

        builder.Property(x => x.Source)
            .HasMaxLength(64)
            .IsRequired();

        // One row per asset — refreshes upsert in place instead of appending history.
        builder.HasIndex(x => x.AssetId)
            .IsUnique();
    }
}
