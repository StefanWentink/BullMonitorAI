using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class ProviderName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockRatings_RatingSources_RatingSourceId",
                table: "StockRatings");

            migrationBuilder.DropTable(
                name: "RatingSources");

            migrationBuilder.DropIndex(
                name: "IX_StockRatings_RatingSourceId",
                table: "StockRatings");

            migrationBuilder.RenameColumn(
                name: "RatingSourceId",
                table: "StockRatings",
                newName: "ProviderName");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ProviderName",
                table: "StockRatings",
                newName: "RatingSourceId");

            migrationBuilder.CreateTable(
                name: "RatingSources",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Website = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RatingSources", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockRatings_RatingSourceId",
                table: "StockRatings",
                column: "RatingSourceId");

            migrationBuilder.CreateIndex(
                name: "IX_RatingSources_Code",
                table: "RatingSources",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockRatings_RatingSources_RatingSourceId",
                table: "StockRatings",
                column: "RatingSourceId",
                principalTable: "RatingSources",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
