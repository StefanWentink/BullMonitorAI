using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddLastCheckedOnToSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "LastCheckedOn",
                table: "ZacksSnapshots",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastCheckedOn",
                table: "TipRanksRatings",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastCheckedOn",
                table: "FinvizSnapshots",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PositionThesisSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EntryPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    EntryScore = table.Column<double>(type: "float", nullable: false),
                    FoundationScore = table.Column<double>(type: "float", nullable: true),
                    CurrentSignalScore = table.Column<double>(type: "float", nullable: true),
                    SignalMomentumScore = table.Column<double>(type: "float", nullable: true),
                    RelativePositioningScore = table.Column<double>(type: "float", nullable: true),
                    TopLeavesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FullBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ExitDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PositionThesisSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PositionThesisSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshots_LastCheckedOn",
                table: "ZacksSnapshots",
                column: "LastCheckedOn");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_LastCheckedOn",
                table: "TipRanksRatings",
                column: "LastCheckedOn");

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_LastCheckedOn",
                table: "FinvizSnapshots",
                column: "LastCheckedOn");

            migrationBuilder.CreateIndex(
                name: "IX_PositionThesisSnapshots_EntryDate",
                table: "PositionThesisSnapshots",
                column: "EntryDate");

            migrationBuilder.CreateIndex(
                name: "IX_PositionThesisSnapshots_StockId_IsActive",
                table: "PositionThesisSnapshots",
                columns: new[] { "StockId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PositionThesisSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_ZacksSnapshots_LastCheckedOn",
                table: "ZacksSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_TipRanksRatings_LastCheckedOn",
                table: "TipRanksRatings");

            migrationBuilder.DropIndex(
                name: "IX_FinvizSnapshots_LastCheckedOn",
                table: "FinvizSnapshots");

            migrationBuilder.DropColumn(
                name: "LastCheckedOn",
                table: "ZacksSnapshots");

            migrationBuilder.DropColumn(
                name: "LastCheckedOn",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "LastCheckedOn",
                table: "FinvizSnapshots");
        }
    }
}
