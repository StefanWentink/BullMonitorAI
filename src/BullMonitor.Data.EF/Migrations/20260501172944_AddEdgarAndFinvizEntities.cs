using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddEdgarAndFinvizEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EdgarFundamentals",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Cik = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Concept = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: true),
                    Value = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: true),
                    FiscalPeriod = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Form = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EdgarFundamentals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EdgarFundamentals_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FinvizSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ForwardPeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PegRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PriceToBook = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PriceToSales = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MarketCap = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: true),
                    EpsThisYearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsNextYearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsNext5YearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsPast5YearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsYoyTtmGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsQoqGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsSurprisePercent = table.Column<double>(type: "float", nullable: true),
                    SalesYoyTtmGrowth = table.Column<double>(type: "float", nullable: true),
                    SalesQoqGrowth = table.Column<double>(type: "float", nullable: true),
                    SalesSurprisePercent = table.Column<double>(type: "float", nullable: true),
                    GrossMargin = table.Column<double>(type: "float", nullable: true),
                    OperatingMargin = table.Column<double>(type: "float", nullable: true),
                    ProfitMargin = table.Column<double>(type: "float", nullable: true),
                    ReturnOnAssets = table.Column<double>(type: "float", nullable: true),
                    ReturnOnEquity = table.Column<double>(type: "float", nullable: true),
                    ReturnOnInvestedCapital = table.Column<double>(type: "float", nullable: true),
                    DebtToEquity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LtDebtToEquity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    QuickRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CurrentRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    DividendYieldTtm = table.Column<double>(type: "float", nullable: true),
                    PayoutRatio = table.Column<double>(type: "float", nullable: true),
                    AnalystRecommendation = table.Column<double>(type: "float", nullable: true),
                    AnalystTargetPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ShortFloat = table.Column<double>(type: "float", nullable: true),
                    ShortRatio = table.Column<double>(type: "float", nullable: true),
                    ShortInterest = table.Column<long>(type: "bigint", nullable: true),
                    InsiderOwnership = table.Column<double>(type: "float", nullable: true),
                    InstitutionalOwnership = table.Column<double>(type: "float", nullable: true),
                    InsiderTransaction = table.Column<double>(type: "float", nullable: true),
                    Beta = table.Column<double>(type: "float", nullable: true),
                    Atr14 = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Rsi14 = table.Column<double>(type: "float", nullable: true),
                    Sma20Distance = table.Column<double>(type: "float", nullable: true),
                    Sma50Distance = table.Column<double>(type: "float", nullable: true),
                    Sma200Distance = table.Column<double>(type: "float", nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ChangePercent = table.Column<double>(type: "float", nullable: true),
                    Volume = table.Column<long>(type: "bigint", nullable: true),
                    AverageVolume = table.Column<long>(type: "bigint", nullable: true),
                    RelativeVolume = table.Column<double>(type: "float", nullable: true),
                    FiftyTwoWeekHigh = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FiftyTwoWeekLow = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FiftyTwoWeekHighDistance = table.Column<double>(type: "float", nullable: true),
                    FiftyTwoWeekLowDistance = table.Column<double>(type: "float", nullable: true),
                    PerfWeek = table.Column<double>(type: "float", nullable: true),
                    PerfMonth = table.Column<double>(type: "float", nullable: true),
                    PerfQuarter = table.Column<double>(type: "float", nullable: true),
                    PerfHalfYear = table.Column<double>(type: "float", nullable: true),
                    PerfYtd = table.Column<double>(type: "float", nullable: true),
                    PerfYear = table.Column<double>(type: "float", nullable: true),
                    Perf3Year = table.Column<double>(type: "float", nullable: true),
                    Perf5Year = table.Column<double>(type: "float", nullable: true),
                    EarningsDate = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinvizSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinvizSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EdgarFundamental_Unique_Per_Fact",
                table: "EdgarFundamentals",
                columns: new[] { "StockId", "Concept", "PeriodEnd", "Form" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EdgarFundamentals_StockId_Concept_PeriodEnd",
                table: "EdgarFundamentals",
                columns: new[] { "StockId", "Concept", "PeriodEnd" });

            migrationBuilder.CreateIndex(
                name: "IX_EdgarFundamentals_SyncDate",
                table: "EdgarFundamentals",
                column: "SyncDate");

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshot_Unique_Per_Stock_Date",
                table: "FinvizSnapshots",
                columns: new[] { "StockId", "SyncDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_AnalystRecommendation",
                table: "FinvizSnapshots",
                column: "AnalystRecommendation");

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_Rsi14",
                table: "FinvizSnapshots",
                column: "Rsi14");

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_SyncDate",
                table: "FinvizSnapshots",
                column: "SyncDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EdgarFundamentals");

            migrationBuilder.DropTable(
                name: "FinvizSnapshots");
        }
    }
}
