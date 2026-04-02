using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class TipRanksRating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksSnapshots");

            migrationBuilder.CreateTable(
                name: "TipRanksRatings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    RatingDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SmartScore = table.Column<int>(type: "int", nullable: true),
                    AnalystBuyCount = table.Column<int>(type: "int", nullable: true),
                    AnalystHoldCount = table.Column<int>(type: "int", nullable: true),
                    AnalystSellCount = table.Column<int>(type: "int", nullable: true),
                    AnalystConsensusLabel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AnalystPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AnalystUpsidePercent = table.Column<double>(type: "float", nullable: true),
                    AiScore = table.Column<int>(type: "int", nullable: true),
                    AiRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AiFinancialScore = table.Column<int>(type: "int", nullable: true),
                    AiTechnicalScore = table.Column<int>(type: "int", nullable: true),
                    AiValuationScore = table.Column<int>(type: "int", nullable: true),
                    AiEarningsCallScore = table.Column<int>(type: "int", nullable: true),
                    TechnicalScore = table.Column<int>(type: "int", nullable: true),
                    TechnicalRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TechnicalMomentum12M = table.Column<double>(type: "float", nullable: true),
                    TechnicalSma21 = table.Column<double>(type: "float", nullable: true),
                    TechnicalSma50 = table.Column<double>(type: "float", nullable: true),
                    TechnicalSma200 = table.Column<double>(type: "float", nullable: true),
                    FundamentalScore = table.Column<int>(type: "int", nullable: true),
                    Pe = table.Column<double>(type: "float", nullable: true),
                    PegRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToBook = table.Column<double>(type: "float", nullable: true),
                    PriceToSales = table.Column<double>(type: "float", nullable: true),
                    Yield = table.Column<double>(type: "float", nullable: true),
                    MarketCap = table.Column<long>(type: "bigint", nullable: true),
                    ReturnOnEquity = table.Column<double>(type: "float", nullable: true),
                    RevenueGrowth = table.Column<double>(type: "float", nullable: true),
                    NewsSentimentScore = table.Column<double>(type: "float", nullable: true),
                    NewsSentimentLabel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    NewsBuzzRatio = table.Column<double>(type: "float", nullable: true),
                    BloggerSignal = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BloggerPositiveCount = table.Column<int>(type: "int", nullable: true),
                    BloggerNegativeCount = table.Column<int>(type: "int", nullable: true),
                    BloggerRatioPositive = table.Column<double>(type: "float", nullable: true),
                    InvestorScore = table.Column<double>(type: "float", nullable: true),
                    InvestorSentiment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    InvestorHolding = table.Column<int>(type: "int", nullable: true),
                    InvestorChange7Days = table.Column<double>(type: "float", nullable: true),
                    InvestorChange30Days = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksRatings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksRatings_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRating_Unique_Per_Stock_Date",
                table: "TipRanksRatings",
                columns: new[] { "StockId", "RatingDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_AiScore",
                table: "TipRanksRatings",
                column: "AiScore");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_RatingDate",
                table: "TipRanksRatings",
                column: "RatingDate");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_SmartScore",
                table: "TipRanksRatings",
                column: "SmartScore");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksRatings");

            migrationBuilder.CreateTable(
                name: "TipRanksSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    AiEarningsCallScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiFinancialScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AiScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiTechnicalScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AiValuationScore = table.Column<byte>(type: "tinyint", nullable: true),
                    AllBuyCount = table.Column<int>(type: "int", nullable: true),
                    AllConsensus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AllHighPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AllHoldCount = table.Column<int>(type: "int", nullable: true),
                    AllLowPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AllPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AllSellCount = table.Column<int>(type: "int", nullable: true),
                    AllUpsidePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestBuyCount = table.Column<int>(type: "int", nullable: true),
                    BestConsensus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BestHighPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestHoldCount = table.Column<int>(type: "int", nullable: true),
                    BestLowPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BestSellCount = table.Column<int>(type: "int", nullable: true),
                    BestUpsidePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BuzzArticlesLastWeek = table.Column<int>(type: "int", nullable: true),
                    BuzzRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BuzzWeeklyAvg = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EpsEstimate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EpsForecast = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EpsReported = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ForwardPeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ForwardPsRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LastRatingDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentimentLabel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SentimentNegativeRatio = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    SentimentPositiveRatio = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    SentimentScore = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    SyncDate = table.Column<DateTime>(type: "datetime2", nullable: false)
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
    }
}
