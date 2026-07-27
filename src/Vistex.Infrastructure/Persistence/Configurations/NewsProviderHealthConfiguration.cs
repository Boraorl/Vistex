using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.News;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class NewsProviderHealthConfiguration : IEntityTypeConfiguration<NewsProviderHealth>
{
    public void Configure(EntityTypeBuilder<NewsProviderHealth> builder)
    {
        builder.ToTable("news_provider_health");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ProviderName)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.LastError)
            .HasMaxLength(512);

        builder.HasIndex(x => x.ProviderName)
            .IsUnique();
    }
}
