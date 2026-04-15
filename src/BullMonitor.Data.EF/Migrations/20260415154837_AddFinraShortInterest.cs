using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddFinraShortInterest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinraShortInterest",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SettlementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CurrentShortPositionQuantity = table.Column<long>(type: "bigint", nullable: true),
                    PreviousShortPositionQuantity = table.Column<long>(type: "bigint", nullable: true),
                    AverageDailyVolumeQuantity = table.Column<long>(type: "bigint", nullable: true),
                    DaysToCoverQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ChangePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MarketClassCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraShortInterest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraShortInterest_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinraShortInterest_Unique_Per_Stock_Date",
                table: "FinraShortInterest",
                columns: new[] { "StockId", "SettlementDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinraShortInterest");
        }
    }
}
