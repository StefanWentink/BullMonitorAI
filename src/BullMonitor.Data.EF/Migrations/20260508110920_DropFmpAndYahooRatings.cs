using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class DropFmpAndYahooRatings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FmpRatings");

            migrationBuilder.DropTable(
                name: "YahooRatings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FmpRatings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    AveragePriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    ConsensusRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RatingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    HighPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    HoldCount = table.Column<int>(type: "int", nullable: false),
                    LatestClose = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LowPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    RatingEventCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FmpRatings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FmpRatings_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "YahooRatings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    AveragePriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    ConsensusRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RatingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    HighPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    HoldCount = table.Column<int>(type: "int", nullable: false),
                    LatestClose = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LowPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    RatingEventCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YahooRatings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_YahooRatings_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FmpRating_Unique_Per_Stock_Date",
                table: "FmpRatings",
                columns: new[] { "StockId", "RatingDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FmpRatings_RatingDate",
                table: "FmpRatings",
                column: "RatingDate");

            migrationBuilder.CreateIndex(
                name: "IX_YahooRating_Unique_Per_Stock_Date",
                table: "YahooRatings",
                columns: new[] { "StockId", "RatingDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YahooRatings_RatingDate",
                table: "YahooRatings",
                column: "RatingDate");
        }
    }
}
