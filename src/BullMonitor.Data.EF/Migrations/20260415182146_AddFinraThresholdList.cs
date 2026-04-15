using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddFinraThresholdList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinraThresholdList",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    TradeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RegShoThresholdFlag = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Rule4320Flag = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    ThresholdListFlag = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    MarketClassCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraThresholdList", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraThresholdList_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinraThresholdList_Unique_Per_Stock_Date",
                table: "FinraThresholdList",
                columns: new[] { "StockId", "TradeDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinraThresholdList");
        }
    }
}
