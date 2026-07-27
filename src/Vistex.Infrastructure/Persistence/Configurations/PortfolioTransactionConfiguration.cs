using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.Portfolio;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class PortfolioTransactionConfiguration : IEntityTypeConfiguration<PortfolioTransaction>
{
    public void Configure(EntityTypeBuilder<PortfolioTransaction> builder)
    {
        builder.ToTable("portfolio_transactions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Side)
            .HasConversion<string>()
            .HasMaxLength(8)
            .IsRequired();

        builder.Property(x => x.Quantity)
            .HasPrecision(24, 8);

        builder.Property(x => x.PricePerUnit)
            .HasPrecision(18, 8);

        builder.Property(x => x.FeeAmount)
            .HasPrecision(18, 8);

        builder.Property(x => x.Note)
            .HasMaxLength(280);

        builder.HasIndex(x => x.AssetId);
        builder.HasIndex(x => x.ExecutedAt);

        builder.HasOne(x => x.Asset)
            .WithMany()
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
