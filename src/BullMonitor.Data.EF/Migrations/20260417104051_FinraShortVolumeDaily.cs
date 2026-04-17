using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class FinraShortVolumeDaily : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinraShortVolumeDaily",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    TradeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShortParQuantity = table.Column<long>(type: "bigint", nullable: false),
                    TotalParQuantity = table.Column<long>(type: "bigint", nullable: false),
                    ShortVolumeRatio = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraShortVolumeDaily", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraShortVolumeDaily_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinraShortVolumeDaily_Unique_Per_Stock_Date",
                table: "FinraShortVolumeDaily",
                columns: new[] { "StockId", "TradeDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinraShortVolumeDaily");
        }
    }
}
