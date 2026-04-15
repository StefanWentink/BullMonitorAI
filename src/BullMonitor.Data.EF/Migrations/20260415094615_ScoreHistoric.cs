using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class ScoreHistoric : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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
                name: "MomentumProfileScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CatalystScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "CompounderScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "MomentumProfileScore",
                table: "StockScoreHistory");
        }
    }
}
