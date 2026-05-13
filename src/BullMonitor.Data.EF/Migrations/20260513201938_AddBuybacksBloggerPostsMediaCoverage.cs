using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class AddBuybacksBloggerPostsMediaCoverage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TipRanksBloggerPosts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Position = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BloggerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BloggerFirm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BloggerRank = table.Column<int>(type: "int", nullable: true),
                    BloggerSuccessRate = table.Column<double>(type: "float", nullable: true),
                    BloggerAvgReturn = table.Column<double>(type: "float", nullable: true),
                    ArticleUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ArticleSite = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksBloggerPosts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksBloggerPosts_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksBuybacks",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(24,4)", precision: 24, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksBuybacks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksBuybacks_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksMediaCoverages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    NeutralCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksMediaCoverages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksMediaCoverages_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksBloggerPosts_ExternalId",
                table: "TipRanksBloggerPosts",
                column: "ExternalId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksBloggerPosts_StockId_Date",
                table: "TipRanksBloggerPosts",
                columns: new[] { "StockId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksBuybacks_StockId_Date",
                table: "TipRanksBuybacks",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksMediaCoverages_StockId_Date",
                table: "TipRanksMediaCoverages",
                columns: new[] { "StockId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipRanksBloggerPosts");

            migrationBuilder.DropTable(
                name: "TipRanksBuybacks");

            migrationBuilder.DropTable(
                name: "TipRanksMediaCoverages");
        }
    }
}
