using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddZacksSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ZacksSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SyncDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ZacksRank = table.Column<byte>(type: "tinyint", nullable: true),
                    ZacksRankText = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Last = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PreviousClose = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Change = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ChangePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Volume = table.Column<long>(type: "bigint", nullable: true),
                    ForwardPeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    TrailingEps = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    DividendYield = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MarketCap = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: true),
                    FiftyTwoWeekHigh = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FiftyTwoWeekLow = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Volatility = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    NextEarningsDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AfterHoursPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterHoursChangePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZacksSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ZacksSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshot_Unique_Per_Stock_Date",
                table: "ZacksSnapshots",
                columns: new[] { "StockId", "SyncDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshots_SyncDate",
                table: "ZacksSnapshots",
                column: "SyncDate");

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshots_ZacksRank",
                table: "ZacksSnapshots",
                column: "ZacksRank");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ZacksSnapshots");
        }
    }
}
