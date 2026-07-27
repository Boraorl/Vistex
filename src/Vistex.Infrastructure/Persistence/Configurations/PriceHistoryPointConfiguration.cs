using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.Market;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class PriceHistoryPointConfiguration : IEntityTypeConfiguration<PriceHistoryPoint>
{
    public void Configure(EntityTypeBuilder<PriceHistoryPoint> builder)
    {
        builder.ToTable("price_history_points");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Symbol)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.ClosePrice)
            .HasPrecision(18, 8);

        // One row per symbol per minute — ticks landing in the same minute upsert in place.
        builder.HasIndex(x => new { x.Symbol, x.BucketStartUtc })
            .IsUnique();

        // Retention cleanup and range queries both scan by time.
        builder.HasIndex(x => x.BucketStartUtc);
    }
}
