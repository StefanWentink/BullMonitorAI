using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddTipRanksAnalystRatingsAndConsensusHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TipRanksAnalystRatings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RatingDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NewRating = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PreviousPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AnalystFirm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AnalystName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AnalystRank = table.Column<int>(type: "int", nullable: true),
                    AnalystSuccessRate = table.Column<double>(type: "float", nullable: true),
                    AnalystAvgReturn = table.Column<double>(type: "float", nullable: true),
                    NewsTitle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NewsUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksAnalystRatings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksAnalystRatings_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksConsensusSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsTopAnalysts = table.Column<bool>(type: "bit", nullable: false),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    HoldCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false),
                    ConsensusRating = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksConsensusSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksConsensusSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksAnalystRating_ExternalId",
                table: "TipRanksAnalystRatings",
                column: "ExternalId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksAnalystRatings_StockId_RatingDate",
                table: "TipRanksAnalystRatings",
                columns: new[] { "StockId", "RatingDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksConsensusSnapshot_Unique_Per_Stock_Date_Series",
                table: "TipRanksConsensusSnapshots",
                columns: new[] { "StockId", "Date", "IsTopAnalysts" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksConsensusSnapshots_StockId",
                table: "TipRanksConsensusSnapshots",
                column: "StockId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksAnalystRatings");

            migrationBuilder.DropTable(
                name: "TipRanksConsensusSnapshots");
        }
    }
}
