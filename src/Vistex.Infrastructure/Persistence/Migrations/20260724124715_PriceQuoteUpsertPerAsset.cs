using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vistex.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PriceQuoteUpsertPerAsset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_price_quotes_AssetId_QuotedAt",
                table: "price_quotes");

            // Pre-existing history piled up one row per refresh cycle — collapse to the
            // single freshest row per asset before the unique index can be applied.
            migrationBuilder.Sql(
                """
                DELETE FROM price_quotes
                WHERE "Id" NOT IN (
                    SELECT DISTINCT ON ("AssetId") "Id"
                    FROM price_quotes
                    ORDER BY "AssetId", "QuotedAt" DESC
                );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_AssetId",
                table: "price_quotes",
                column: "AssetId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_price_quotes_AssetId",
                table: "price_quotes");

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_AssetId_QuotedAt",
                table: "price_quotes",
                columns: new[] { "AssetId", "QuotedAt" });
        }
    }
}
