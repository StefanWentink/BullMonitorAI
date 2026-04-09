using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddInsiderActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "InsiderBuyCount3M",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InsiderBuyersCount3M",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InsiderSellCount3M",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InsiderSellersCount3M",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InsiderBuyCount3M",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "InsiderBuyersCount3M",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "InsiderSellCount3M",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "InsiderSellersCount3M",
                table: "TipRanksRatings");
        }
    }
}
