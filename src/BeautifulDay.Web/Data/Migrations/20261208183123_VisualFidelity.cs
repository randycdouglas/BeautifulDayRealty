using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BeautifulDay.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class VisualFidelity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CardMediaId",
                table: "SitePages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "AcquiredOn",
                table: "Media",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Credit",
                table: "Media",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "License",
                table: "Media",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RightsNote",
                table: "Media",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "Media",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "Media",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_SitePages_CardMediaId",
                table: "SitePages",
                column: "CardMediaId");

            migrationBuilder.AddForeignKey(
                name: "FK_SitePages_Media_CardMediaId",
                table: "SitePages",
                column: "CardMediaId",
                principalTable: "Media",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SitePages_Media_CardMediaId",
                table: "SitePages");

            migrationBuilder.DropIndex(
                name: "IX_SitePages_CardMediaId",
                table: "SitePages");

            migrationBuilder.DropColumn(
                name: "CardMediaId",
                table: "SitePages");

            migrationBuilder.DropColumn(
                name: "AcquiredOn",
                table: "Media");

            migrationBuilder.DropColumn(
                name: "Credit",
                table: "Media");

            migrationBuilder.DropColumn(
                name: "License",
                table: "Media");

            migrationBuilder.DropColumn(
                name: "RightsNote",
                table: "Media");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Media");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "Media");
        }
    }
}
