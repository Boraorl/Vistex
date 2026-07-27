using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vistex.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNewsTaxonomyAndProviderHealth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "news_articles",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EnrichmentAt",
                table: "news_articles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Importance",
                table: "news_articles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sentiment",
                table: "news_articles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "news_provider_health",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    LastSuccessAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastFailureAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastError = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    LastItemCount = table.Column<int>(type: "integer", nullable: false),
                    LastLatencyMs = table.Column<int>(type: "integer", nullable: false),
                    ConsecutiveFailures = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_news_provider_health", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_news_articles_Category",
                table: "news_articles",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_news_articles_Importance",
                table: "news_articles",
                column: "Importance");

            migrationBuilder.CreateIndex(
                name: "IX_news_provider_health_ProviderName",
                table: "news_provider_health",
                column: "ProviderName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "news_provider_health");

            migrationBuilder.DropIndex(
                name: "IX_news_articles_Category",
                table: "news_articles");

            migrationBuilder.DropIndex(
                name: "IX_news_articles_Importance",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "EnrichmentAt",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "Importance",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "Sentiment",
                table: "news_articles");
        }
    }
}
