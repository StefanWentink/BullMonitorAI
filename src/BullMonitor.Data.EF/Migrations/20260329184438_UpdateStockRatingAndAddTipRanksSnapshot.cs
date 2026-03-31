using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class UpdateStockRatingAndAddTipRanksSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BuyCount",
                table: "StockRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HoldCount",
                table: "StockRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Score",
                table: "StockRatings",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SellCount",
                table: "StockRatings",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TipRanksSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SyncDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AllBuyCount = table.Column<int>(type: "int", nullable: true),
                    AllHoldCount = table.Column<int>(type: "int", nullable: true),
                    AllSellCount = table.Column<int>(type: "int", nullable: true),
                    AllConsensus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AllPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AllHighPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AllLowPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AllUpsidePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestBuyCount = table.Column<int>(type: "int", nullable: true),
                    BestHoldCount = table.Column<int>(type: "int", nullable: true),
                    BestSellCount = table.Column<int>(type: "int", nullable: true),
                    BestConsensus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BestPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestHighPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestLowPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestUpsidePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LastRatingDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AiScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AiFinancialScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiTechnicalScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiValuationScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiEarningsCallScore = table.Column<byte>(type: "tinyint", nullable: true),
                    SentimentScore = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    SentimentPositiveRatio = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    SentimentNegativeRatio = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    SentimentLabel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BuzzRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BuzzArticlesLastWeek = table.Column<int>(type: "int", nullable: true),
                    BuzzWeeklyAvg = table.Column<int>(type: "int", nullable: true),
                    EpsReported = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EpsEstimate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EpsForecast = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ForwardPeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ForwardPsRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksSnapshot_Unique_Per_Stock_Date",
                table: "TipRanksSnapshots",
                columns: new[] { "StockId", "SyncDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksSnapshots_AiScore",
                table: "TipRanksSnapshots",
                column: "AiScore");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksSnapshots_SyncDate",
                table: "TipRanksSnapshots",
                column: "SyncDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksSnapshots");

            migrationBuilder.DropColumn(
                name: "BuyCount",
                table: "StockRatings");

            migrationBuilder.DropColumn(
                name: "HoldCount",
                table: "StockRatings");

            migrationBuilder.DropColumn(
                name: "Score",
                table: "StockRatings");

            migrationBuilder.DropColumn(
                name: "SellCount",
                table: "StockRatings");
        }
    }
}
