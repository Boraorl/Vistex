using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vistex.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNewsArticleContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ContentFetchedAt",
                table: "news_articles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContentHtml",
                table: "news_articles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "news_articles",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "news_articles",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContentFetchedAt",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "ContentHtml",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "news_articles");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "news_articles");
        }
    }
}
