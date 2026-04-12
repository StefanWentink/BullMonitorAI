using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddTipRanksTimeSeries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Beta",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "EnterpriseValue",
                table: "TipRanksRatings",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EpsGrowth",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EpsTtm",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "PayoutRatio",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "PriceFreeCashFlowRatio",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "StatCurrentRatio",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "StatDebtToEquity",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "StatGrossMargin",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "StatNetMargin",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "StatOperatingMargin",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "StatReturnOnAssets",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TechnicalBollingerLower",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TechnicalBollingerUpper",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TechnicalMacdLine",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TechnicalMacdSignal",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TechnicalRsi14",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "YieldForward",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TipRanksDividends",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PayDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Yield = table.Column<double>(type: "float", nullable: true),
                    Frequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksDividends", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksDividends_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksEarningsRecords",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: false),
                    FiscalQuarter = table.Column<int>(type: "int", nullable: false),
                    ReportedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EpsEstimate = table.Column<double>(type: "float", nullable: true),
                    EpsActual = table.Column<double>(type: "float", nullable: true),
                    EpsSurprisePercent = table.Column<double>(type: "float(10)", precision: 10, scale: 6, nullable: true),
                    RevenueEstimate = table.Column<double>(type: "float", nullable: true),
                    RevenueActual = table.Column<double>(type: "float", nullable: true),
                    RevenueSurprisePercent = table.Column<double>(type: "float(10)", precision: 10, scale: 6, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksEarningsRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksEarningsRecords_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksHedgeFundActivity",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalHolders = table.Column<int>(type: "int", nullable: true),
                    HoldersChange = table.Column<int>(type: "int", nullable: true),
                    TotalShares = table.Column<long>(type: "bigint", nullable: true),
                    SharesChange = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksHedgeFundActivity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksHedgeFundActivity_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksInsiderTransactions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TransactionDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TransactionType = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SharesAmount = table.Column<long>(type: "bigint", nullable: true),
                    InsiderName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    InsiderRole = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksInsiderTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksInsiderTransactions_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksOptionsActivity",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    PutCallRatio = table.Column<double>(type: "float", nullable: true),
                    CallVolume = table.Column<long>(type: "bigint", nullable: true),
                    PutVolume = table.Column<long>(type: "bigint", nullable: true),
                    ImpliedVolatility = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksOptionsActivity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksOptionsActivity_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDividend_Unique_Per_Stock_ExDate",
                table: "TipRanksDividends",
                columns: new[] { "StockId", "ExDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDividends_StockId",
                table: "TipRanksDividends",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksEarningsRecord_Unique_Per_Stock_FY_FQ",
                table: "TipRanksEarningsRecords",
                columns: new[] { "StockId", "FiscalYear", "FiscalQuarter" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksEarningsRecords_StockId",
                table: "TipRanksEarningsRecords",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksHedgeFundActivity_StockId",
                table: "TipRanksHedgeFundActivity",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksHedgeFundActivity_Unique_Per_Stock_Date",
                table: "TipRanksHedgeFundActivity",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksInsiderTransaction_ExternalId",
                table: "TipRanksInsiderTransactions",
                column: "ExternalId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksInsiderTransactions_StockId_TransactionDate",
                table: "TipRanksInsiderTransactions",
                columns: new[] { "StockId", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksOptionsActivity_StockId",
                table: "TipRanksOptionsActivity",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksOptionsActivity_Unique_Per_Stock_Date",
                table: "TipRanksOptionsActivity",
                columns: new[] { "StockId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksDividends");

            migrationBuilder.DropTable(
                name: "TipRanksEarningsRecords");

            migrationBuilder.DropTable(
                name: "TipRanksHedgeFundActivity");

            migrationBuilder.DropTable(
                name: "TipRanksInsiderTransactions");

            migrationBuilder.DropTable(
                name: "TipRanksOptionsActivity");

            migrationBuilder.DropColumn(
                name: "Beta",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "EnterpriseValue",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "EpsGrowth",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "EpsTtm",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "PayoutRatio",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "PriceFreeCashFlowRatio",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "StatCurrentRatio",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "StatDebtToEquity",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "StatGrossMargin",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "StatNetMargin",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "StatOperatingMargin",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "StatReturnOnAssets",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalBollingerLower",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalBollingerUpper",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalMacdLine",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalMacdSignal",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalRsi14",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "YieldForward",
                table: "TipRanksRatings");
        }
    }
}
