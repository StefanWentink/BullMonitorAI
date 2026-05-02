using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddEntryScoreToStockTransaction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "EntryOverallScore",
                table: "StockTransactions",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntryRank",
                table: "StockTransactions",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EntryOverallScore",
                table: "StockTransactions");

            migrationBuilder.DropColumn(
                name: "EntryRank",
                table: "StockTransactions");
        }
    }
}
