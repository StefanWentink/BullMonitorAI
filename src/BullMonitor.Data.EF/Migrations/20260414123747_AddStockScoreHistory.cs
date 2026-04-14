using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddStockScoreHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StockScoreHistory",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SnapshotDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OverallScore = table.Column<double>(type: "float", nullable: true),
                    MomentumScore = table.Column<double>(type: "float", nullable: true),
                    FundamentalScore = table.Column<double>(type: "float", nullable: true),
                    GrowthScore = table.Column<double>(type: "float", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockScoreHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockScoreHistory_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_SnapshotDate",
                table: "StockScoreHistory",
                column: "SnapshotDate");

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_StockId_SnapshotDate",
                table: "StockScoreHistory",
                columns: new[] { "StockId", "SnapshotDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockScoreHistory");
        }
    }
}
