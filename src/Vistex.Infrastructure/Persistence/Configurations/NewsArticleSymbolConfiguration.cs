using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.News;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class NewsArticleSymbolConfiguration : IEntityTypeConfiguration<NewsArticleSymbol>
{
    public void Configure(EntityTypeBuilder<NewsArticleSymbol> builder)
    {
        builder.ToTable("news_article_symbols");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Symbol)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.MatchType)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Confidence)
            .HasPrecision(5, 4);

        builder.HasIndex(x => new { x.NewsArticleId, x.Symbol })
            .IsUnique();

        builder.HasIndex(x => x.Symbol);

        builder.HasOne<NewsArticle>()
            .WithMany()
            .HasForeignKey(x => x.NewsArticleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
