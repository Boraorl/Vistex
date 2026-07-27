using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.Market;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("assets");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Symbol)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.BaseCurrency)
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(x => x.QuoteCurrency)
            .HasMaxLength(16)
            .IsRequired();

        builder.HasIndex(x => x.Symbol)
            .IsUnique();

        builder.HasMany<PriceQuote>()
            .WithOne(x => x.Asset)
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
