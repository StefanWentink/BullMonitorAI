using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddShortInterest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ShortInterestPercent",
                table: "TipRanksRatings",
                type: "decimal(8,6)",
                precision: 8,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ShortRatioDays",
                table: "TipRanksRatings",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShortInterestPercent",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "ShortRatioDays",
                table: "TipRanksRatings");
        }
    }
}
