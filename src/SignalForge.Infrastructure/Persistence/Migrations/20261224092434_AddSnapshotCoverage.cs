using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSnapshotCoverage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SnapshotCoverage",
                columns: table => new
                {
                    ScopeKeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Dataset = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Entity = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSuccessfulCheckAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NextDueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RetryNotBefore = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ExpectedItemCount = table.Column<long>(type: "bigint", nullable: true),
                    ValidatedItemCount = table.Column<long>(type: "bigint", nullable: true),
                    LastJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SnapshotCoverage", x => x.ScopeKeyHash);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotCoverage_LastJobId",
                table: "SnapshotCoverage",
                column: "LastJobId");

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotCoverage_Source_Dataset_Entity",
                table: "SnapshotCoverage",
                columns: new[] { "Source", "Dataset", "Entity" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SnapshotCoverage");
        }
    }
}
