using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vistex.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceHistoryPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "price_history_points",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BucketStartUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClosePrice = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_history_points", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_price_history_points_BucketStartUtc",
                table: "price_history_points",
                column: "BucketStartUtc");

            migrationBuilder.CreateIndex(
                name: "IX_price_history_points_Symbol_BucketStartUtc",
                table: "price_history_points",
                columns: new[] { "Symbol", "BucketStartUtc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "price_history_points");
        }
    }
}
