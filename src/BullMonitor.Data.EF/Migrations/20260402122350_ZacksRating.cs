using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class ZacksRating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "EpsCurrentYearEstimate",
                table: "ZacksSnapshots",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EpsLatestSurprise",
                table: "ZacksSnapshots",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EpsNextYearEstimate",
                table: "ZacksSnapshots",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EpsCurrentYearEstimate",
                table: "ZacksSnapshots");

            migrationBuilder.DropColumn(
                name: "EpsLatestSurprise",
                table: "ZacksSnapshots");

            migrationBuilder.DropColumn(
                name: "EpsNextYearEstimate",
                table: "ZacksSnapshots");
        }
    }
}
