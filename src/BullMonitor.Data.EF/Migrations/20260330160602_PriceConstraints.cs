using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class PriceConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockPrice_High_GreaterOrEqual_Close",
                table: "StockPrices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockPrice_High_GreaterOrEqual_Open",
                table: "StockPrices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockPrice_Low_LessOrEqual_Close",
                table: "StockPrices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockPrice_Low_LessOrEqual_Open",
                table: "StockPrices");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_StockPrice_High_GreaterOrEqual_Close",
                table: "StockPrices",
                sql: "[High] >= [Close]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockPrice_High_GreaterOrEqual_Open",
                table: "StockPrices",
                sql: "[High] >= [Open]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockPrice_Low_LessOrEqual_Close",
                table: "StockPrices",
                sql: "[Low] <= [Close]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockPrice_Low_LessOrEqual_Open",
                table: "StockPrices",
                sql: "[Low] <= [Open]");
        }
    }
}
