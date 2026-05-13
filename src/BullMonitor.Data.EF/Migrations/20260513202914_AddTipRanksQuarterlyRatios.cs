using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddTipRanksQuarterlyRatios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TipRanksQuarterlyRatios",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: false),
                    FiscalPeriod = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    GrossProfitMargin = table.Column<double>(type: "float", nullable: true),
                    OperatingProfitMargin = table.Column<double>(type: "float", nullable: true),
                    NetProfitMargin = table.Column<double>(type: "float", nullable: true),
                    EbitdaMargin = table.Column<double>(type: "float", nullable: true),
                    EbitMargin = table.Column<double>(type: "float", nullable: true),
                    ReturnOnEquity = table.Column<double>(type: "float", nullable: true),
                    ReturnOnAssets = table.Column<double>(type: "float", nullable: true),
                    ReturnOnInvestedCapital = table.Column<double>(type: "float", nullable: true),
                    ReturnOnCapitalEmployed = table.Column<double>(type: "float", nullable: true),
                    ReturnOnTangibleAssets = table.Column<double>(type: "float", nullable: true),
                    FreeCashFlowPerShare = table.Column<double>(type: "float", nullable: true),
                    OperatingCashFlowPerShare = table.Column<double>(type: "float", nullable: true),
                    FreeCashFlowYield = table.Column<double>(type: "float", nullable: true),
                    IncomeQuality = table.Column<double>(type: "float", nullable: true),
                    FreeCashFlowOperatingCashFlowRatio = table.Column<double>(type: "float", nullable: true),
                    DebtToEquityRatio = table.Column<double>(type: "float", nullable: true),
                    DebtToAssetsRatio = table.Column<double>(type: "float", nullable: true),
                    CurrentRatio = table.Column<double>(type: "float", nullable: true),
                    QuickRatio = table.Column<double>(type: "float", nullable: true),
                    InterestCoverageRatio = table.Column<double>(type: "float", nullable: true),
                    NetDebtToEbitda = table.Column<double>(type: "float", nullable: true),
                    AssetTurnover = table.Column<double>(type: "float", nullable: true),
                    ReceivablesTurnover = table.Column<double>(type: "float", nullable: true),
                    InventoryTurnover = table.Column<double>(type: "float", nullable: true),
                    CashConversionCycle = table.Column<double>(type: "float", nullable: true),
                    PriceToEarningsRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToSalesRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToBookRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToFreeCashFlowRatio = table.Column<double>(type: "float", nullable: true),
                    EvToEbitda = table.Column<double>(type: "float", nullable: true),
                    EvToSales = table.Column<double>(type: "float", nullable: true),
                    EarningsYield = table.Column<double>(type: "float", nullable: true),
                    RevenuePerShare = table.Column<double>(type: "float", nullable: true),
                    NetIncomePerShare = table.Column<double>(type: "float", nullable: true),
                    ShareholdersEquityPerShare = table.Column<double>(type: "float", nullable: true),
                    TangibleBookValuePerShare = table.Column<double>(type: "float", nullable: true),
                    ResearchAndDevelopmentToRevenue = table.Column<double>(type: "float", nullable: true),
                    StockBasedCompensationToRevenue = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksQuarterlyRatios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksQuarterlyRatios_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksQuarterlyRatios_StockId_FY_FP",
                table: "TipRanksQuarterlyRatios",
                columns: new[] { "StockId", "FiscalYear", "FiscalPeriod" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksQuarterlyRatios");
        }
    }
}
