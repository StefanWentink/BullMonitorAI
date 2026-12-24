using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSnapshotClaimLease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClaimExpiresAt",
                table: "SnapshotCoverage",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                table: "SnapshotCoverage",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotCoverage_ClaimExpiresAt",
                table: "SnapshotCoverage",
                column: "ClaimExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SnapshotCoverage_ClaimExpiresAt",
                table: "SnapshotCoverage");

            migrationBuilder.DropColumn(
                name: "ClaimExpiresAt",
                table: "SnapshotCoverage");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                table: "SnapshotCoverage");
        }
    }
}
