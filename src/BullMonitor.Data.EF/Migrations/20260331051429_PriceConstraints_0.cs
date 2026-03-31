using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class PriceConstraints_0 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockPrice_Prices_Positive",
                table: "StockPrices");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockPrice_Prices_Positive",
                table: "StockPrices",
                sql: "[High] > 0 AND [Low] >= 0 AND [Open] >= 0 AND [Close] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockPrice_Prices_Positive",
                table: "StockPrices");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockPrice_Prices_Positive",
                table: "StockPrices",
                sql: "[High] > 0 AND [Low] > 0 AND [Open] > 0 AND [Close] > 0");
        }
    }
}
