using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AverageDecimmal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "BuzzWeeklyAvg",
                table: "TipRanksSnapshots",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "BuzzWeeklyAvg",
                table: "TipRanksSnapshots",
                type: "int",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);
        }
    }
}
