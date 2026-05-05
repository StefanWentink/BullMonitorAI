using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class CleanupStockScoreHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CatalystScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "CompounderScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "CompoundingQualityScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "ConvictionScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "DataCoverage",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "EstimateEngineScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "MomentumProfileScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "QualityScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "Rank",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "SmartMoneyScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "UniverseSize",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "ValueCatalystScore",
                table: "StockScoreHistory");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "CatalystScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CompounderScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CompoundingQualityScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ConvictionScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DataCoverage",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EstimateEngineScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MomentumProfileScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "QualityScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rank",
                table: "StockScoreHistory",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SmartMoneyScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UniverseSize",
                table: "StockScoreHistory",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ValueCatalystScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);
        }
    }
}
