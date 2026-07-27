using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vistex.Domain.News;

namespace Vistex.Infrastructure.Persistence.Configurations;

internal sealed class NewsArticleConfiguration : IEntityTypeConfiguration<NewsArticle>
{
    public void Configure(EntityTypeBuilder<NewsArticle> builder)
    {
        builder.ToTable("news_articles");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(x => x.Url)
            .HasMaxLength(1024)
            .IsRequired();

        builder.Property(x => x.NormalizedUrl)
            .HasMaxLength(1024)
            .IsRequired();

        builder.Property(x => x.Source)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Summary)
            .HasMaxLength(1024);

        builder.Property(x => x.ContentHtml)
            .HasColumnType("text");

        builder.Property(x => x.ImageUrl)
            .HasMaxLength(1024);

        builder.Property(x => x.Category)
            .HasMaxLength(32);

        builder.Property(x => x.CategoryConfidence)
            .HasPrecision(4, 2);

        builder.Property(x => x.Importance)
            .HasMaxLength(16);

        builder.Property(x => x.ImportanceConfidence)
            .HasPrecision(4, 2);

        builder.Property(x => x.Sentiment)
            .HasMaxLength(16);

        builder.Property(x => x.SentimentConfidence)
            .HasPrecision(4, 2);

        builder.Property(x => x.SourceReliability)
            .HasPrecision(4, 2);

        builder.HasIndex(x => x.NormalizedUrl)
            .IsUnique();

        builder.HasIndex(x => x.PublishedAt);
        builder.HasIndex(x => x.Category);
        builder.HasIndex(x => x.Importance);

        builder.HasOne<NewsArticle>()
            .WithMany()
            .HasForeignKey(x => x.DuplicateOfId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
