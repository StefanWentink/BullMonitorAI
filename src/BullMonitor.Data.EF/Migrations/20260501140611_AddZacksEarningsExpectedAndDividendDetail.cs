using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddZacksEarningsExpectedAndDividendDetail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DividendFrequency",
                table: "ZacksSnapshots",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DividendPerShare",
                table: "ZacksSnapshots",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExDividendDate",
                table: "ZacksSnapshots",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DividendFrequency",
                table: "ZacksSnapshots");

            migrationBuilder.DropColumn(
                name: "DividendPerShare",
                table: "ZacksSnapshots");

            migrationBuilder.DropColumn(
                name: "ExDividendDate",
                table: "ZacksSnapshots");
        }
    }
}
