using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddAnalystLeaderboardIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_TipRanksAnalystRating_AnalystName_RatingDate",
                table: "TipRanksAnalystRatings",
                columns: new[] { "AnalystName", "RatingDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TipRanksAnalystRating_AnalystName_RatingDate",
                table: "TipRanksAnalystRatings");
        }
    }
}
