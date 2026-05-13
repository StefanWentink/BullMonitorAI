using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddConsensusStrongBuyStrongSell : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Truncate stale rows — leaf table with no FK dependents, self-healing on next sync.
            migrationBuilder.Sql("DELETE FROM [TipRanksConsensusSnapshots];");

            migrationBuilder.AddColumn<int>(
                name: "StrongBuyCount",
                table: "TipRanksConsensusSnapshots",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StrongSellCount",
                table: "TipRanksConsensusSnapshots",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StrongBuyCount",
                table: "TipRanksConsensusSnapshots");

            migrationBuilder.DropColumn(
                name: "StrongSellCount",
                table: "TipRanksConsensusSnapshots");
        }
    }
}
