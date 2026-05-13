using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddTipRanksInsiderMonthlySummary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TipRanksInsiderMonthlySummaries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false),
                    BuyAmount = table.Column<long>(type: "bigint", nullable: false),
                    SellAmount = table.Column<long>(type: "bigint", nullable: false),
                    InformativeBuyCount = table.Column<int>(type: "int", nullable: false),
                    InformativeSellCount = table.Column<int>(type: "int", nullable: false),
                    InformativeBuyAmount = table.Column<long>(type: "bigint", nullable: false),
                    InformativeSellAmount = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksInsiderMonthlySummaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksInsiderMonthlySummaries_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksInsiderMonthlySummaries_StockId_Date",
                table: "TipRanksInsiderMonthlySummaries",
                columns: new[] { "StockId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksInsiderMonthlySummaries");
        }
    }
}
