using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vistex.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaxonomyConfidenceAndSourceReliability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CategoryConfidence",
                table: "news_articles",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImportanceConfidence",
                table: "news_articles",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SentimentConfidence",
                table: "news_articles",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SourceReliability",
                table: "news_articles",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CategoryConfidence",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "ImportanceConfidence",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "SentimentConfidence",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "SourceReliability",
                table: "news_articles");
        }
    }
}
