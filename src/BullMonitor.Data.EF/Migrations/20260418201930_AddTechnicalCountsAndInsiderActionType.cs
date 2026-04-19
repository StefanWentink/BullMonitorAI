using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddTechnicalCountsAndInsiderActionType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TechnicalBuyCount",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TechnicalNeutralCount",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TechnicalSellCount",
                table: "TipRanksRatings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActionType",
                table: "TipRanksInsiderTransactions",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TechnicalBuyCount",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalNeutralCount",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "TechnicalSellCount",
                table: "TipRanksRatings");

            migrationBuilder.DropColumn(
                name: "ActionType",
                table: "TipRanksInsiderTransactions");
        }
    }
}
