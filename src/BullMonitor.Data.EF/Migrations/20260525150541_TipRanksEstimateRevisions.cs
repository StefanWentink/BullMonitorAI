using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Migrations
{
    /// <inheritdoc />
    public partial class TipRanksEstimateRevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TipRanksEstimateRevisions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: false),
                    FiscalQuarter = table.Column<int>(type: "int", nullable: false),
                    SnapshotDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EpsEstimate = table.Column<double>(type: "float", nullable: true),
                    RevenueEstimate = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksEstimateRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksEstimateRevisions_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksEstimateRevision_Unique",
                table: "TipRanksEstimateRevisions",
                columns: new[] { "StockId", "FiscalYear", "FiscalQuarter", "SnapshotDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksEstimateRevisions_StockId",
                table: "TipRanksEstimateRevisions",
                column: "StockId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksEstimateRevisions");
        }
    }
}
