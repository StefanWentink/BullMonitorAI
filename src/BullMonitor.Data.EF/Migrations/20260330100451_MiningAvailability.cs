using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class MiningAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_StockProviderAvailabilities",
                table: "StockProviderAvailabilities");

            migrationBuilder.AddColumn<int>(
                name: "Id",
                table: "StockProviderAvailabilities",
                type: "int",
                nullable: false,
                defaultValue: 0)
                .Annotation("SqlServer:Identity", "1, 1");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StockProviderAvailabilities",
                table: "StockProviderAvailabilities",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_StockProviderAvailabilities_StockId_ProviderName",
                table: "StockProviderAvailabilities",
                columns: new[] { "StockId", "ProviderName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_StockProviderAvailabilities",
                table: "StockProviderAvailabilities");

            migrationBuilder.DropIndex(
                name: "IX_StockProviderAvailabilities_StockId_ProviderName",
                table: "StockProviderAvailabilities");

            migrationBuilder.DropColumn(
                name: "Id",
                table: "StockProviderAvailabilities");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StockProviderAvailabilities",
                table: "StockProviderAvailabilities",
                columns: new[] { "StockId", "ProviderName" });
        }
    }
}
