using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Migrations
{
    /// <inheritdoc />
    public partial class FinvizEarningsDateParsed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EarningsDateTiming",
                table: "FinvizSnapshots",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "NextEarningsDate",
                table: "FinvizSnapshots",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EarningsDateTiming",
                table: "FinvizSnapshots");

            migrationBuilder.DropColumn(
                name: "NextEarningsDate",
                table: "FinvizSnapshots");
        }
    }
}
