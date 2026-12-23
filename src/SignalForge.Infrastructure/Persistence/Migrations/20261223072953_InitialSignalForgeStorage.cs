using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSignalForgeStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DataSources",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsRetired = table.Column<bool>(type: "bit", nullable: false),
                    RetiredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataSources", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "SyncJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CompletedCount = table.Column<long>(type: "bigint", nullable: false),
                    TotalCount = table.Column<long>(type: "bigint", nullable: true),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancellationRequestedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Retrievals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Origin = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    RetrievedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SourcePublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ContentHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    ContentLength = table.Column<long>(type: "bigint", nullable: false),
                    RecordCount = table.Column<int>(type: "int", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Retrievals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Retrievals_DataSources_SourceKey",
                        column: x => x.SourceKey,
                        principalTable: "DataSources",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Retrievals_SyncJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "SyncJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinraFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TradeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RetrievalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraFiles_Retrievals_RetrievalId",
                        column: x => x.RetrievalId,
                        principalTable: "Retrievals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinraVolumes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ShortVolume = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    ShortExemptVolume = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    TotalVolume = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Market = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraVolumes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraVolumes_FinraFiles_FileId",
                        column: x => x.FileId,
                        principalTable: "FinraFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "DataSources",
                columns: new[] { "Key", "DisplayName", "IsRetired", "Notes", "RetiredAt" },
                values: new object[] { "finra-daily-short-sale-volume", "FINRA daily short sale volume", false, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_FinraFiles_RetrievalId",
                table: "FinraFiles",
                column: "RetrievalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinraFiles_TradeDate",
                table: "FinraFiles",
                column: "TradeDate");

            migrationBuilder.CreateIndex(
                name: "IX_FinraVolumes_FileId_Symbol",
                table: "FinraVolumes",
                columns: new[] { "FileId", "Symbol" });

            migrationBuilder.CreateIndex(
                name: "IX_Retrievals_JobId",
                table: "Retrievals",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_Retrievals_SourceKey_ContentHash",
                table: "Retrievals",
                columns: new[] { "SourceKey", "ContentHash" });

            migrationBuilder.CreateIndex(
                name: "IX_Retrievals_SourceKey_Origin_RetrievedAt",
                table: "Retrievals",
                columns: new[] { "SourceKey", "Origin", "RetrievedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SyncJobs_CreatedAt",
                table: "SyncJobs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SyncJobs_Source",
                table: "SyncJobs",
                column: "Source",
                unique: true,
                filter: "[Status] IN ('Queued', 'Running')");

            migrationBuilder.CreateIndex(
                name: "IX_SyncJobs_Status_CreatedAt",
                table: "SyncJobs",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinraVolumes");

            migrationBuilder.DropTable(
                name: "FinraFiles");

            migrationBuilder.DropTable(
                name: "Retrievals");

            migrationBuilder.DropTable(
                name: "DataSources");

            migrationBuilder.DropTable(
                name: "SyncJobs");
        }
    }
}
