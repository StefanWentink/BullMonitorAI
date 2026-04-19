using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddDrugPipelineAndConsensusExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AnalystHighPriceTarget",
                table: "TipRanksRatings",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AnalystLowPriceTarget",
                table: "TipRanksRatings",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BestAnalystBuyCount",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BestAnalystConsensusLabel",
                table: "TipRanksRatings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BestAnalystHighPriceTarget",
                table: "TipRanksRatings",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BestAnalystHoldCount",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BestAnalystLowPriceTarget",
                table: "TipRanksRatings",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BestAnalystPriceTarget",
                table: "TipRanksRatings",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BestAnalystSellCount",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BestAnalystUpsidePercent",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TipRanksDrugPipelineEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Condition = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Stage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    StudyName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksDrugPipelineEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksDrugPipelineEntries_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDrugPipelineEntries_StockId",
                table: "TipRanksDrugPipelineEntries",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDrugPipelineEntry_Unique_Per_Stock_Name_Stage",
                table: "TipRanksDrugPipelineEntries",
                columns: new[] { "StockId", "Name", "Stage" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksDrugPipelineEntries");

            migrationBuilder.DropColumn(
                name: "AnalystHighPriceTarget",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "AnalystLowPriceTarget",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystBuyCount",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystConsensusLabel",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystHighPriceTarget",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystHoldCount",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystLowPriceTarget",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystPriceTarget",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystSellCount",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "BestAnalystUpsidePercent",
                table: "TipRanksRatings");
        }
    }
}
