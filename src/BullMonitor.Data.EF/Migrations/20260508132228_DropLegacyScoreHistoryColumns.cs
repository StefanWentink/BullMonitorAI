using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class DropLegacyScoreHistoryColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockScoreHistory_OverallScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FoundationScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FundamentalScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "GrowthScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "MomentumScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "OpportunityScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "OverallScore",
                table: "StockScoreHistory");

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_ConvictionScore",
                table: "StockScoreHistory",
                column: "ConvictionScore");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockScoreHistory_ConvictionScore",
                table: "StockScoreHistory");

            migrationBuilder.AddColumn<double>(
                name: "FoundationScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "FundamentalScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "GrowthScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MomentumScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "OpportunityScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "OverallScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_OverallScore",
                table: "StockScoreHistory",
                column: "OverallScore");
        }
    }
}
