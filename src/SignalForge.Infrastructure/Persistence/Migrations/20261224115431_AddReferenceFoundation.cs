using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SignalForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReferenceFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClassificationSchemes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Version = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassificationSchemes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassificationSchemes_DataSources_SourceKey",
                        column: x => x.SourceKey,
                        principalTable: "DataSources",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Issuers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Issuers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Securities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SecurityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Securities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassificationNodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassificationNodes", x => x.Id);
                    table.UniqueConstraint("AK_ClassificationNodes_SchemeId_Id", x => new { x.SchemeId, x.Id });
                    table.ForeignKey(
                        name: "FK_ClassificationNodes_ClassificationNodes_SchemeId_ParentId",
                        columns: x => new { x.SchemeId, x.ParentId },
                        principalTable: "ClassificationNodes",
                        principalColumns: new[] { "SchemeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassificationNodes_ClassificationSchemes_SchemeId",
                        column: x => x.SchemeId,
                        principalTable: "ClassificationSchemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReferenceIdentifierEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SecurityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdentifierType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveThrough = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferenceIdentifierEvidence", x => x.Id);
                    table.CheckConstraint("CK_ReferenceIdentifierEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]");
                    table.CheckConstraint("CK_ReferenceIdentifierEvidence_Target", "([IssuerId] IS NULL AND [SecurityId] IS NOT NULL) OR ([IssuerId] IS NOT NULL AND [SecurityId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_ReferenceIdentifierEvidence_DataSources_SourceKey",
                        column: x => x.SourceKey,
                        principalTable: "DataSources",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReferenceIdentifierEvidence_Issuers_IssuerId",
                        column: x => x.IssuerId,
                        principalTable: "Issuers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReferenceIdentifierEvidence_Securities_SecurityId",
                        column: x => x.SecurityId,
                        principalTable: "Securities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecurityIssuerEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SecurityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveThrough = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityIssuerEvidence", x => x.Id);
                    table.CheckConstraint("CK_SecurityIssuerEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]");
                    table.ForeignKey(
                        name: "FK_SecurityIssuerEvidence_DataSources_SourceKey",
                        column: x => x.SourceKey,
                        principalTable: "DataSources",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecurityIssuerEvidence_Issuers_IssuerId",
                        column: x => x.IssuerId,
                        principalTable: "Issuers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecurityIssuerEvidence_Securities_SecurityId",
                        column: x => x.SecurityId,
                        principalTable: "Securities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecurityListingEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SecurityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Exchange = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Ticker = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveThrough = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityListingEvidence", x => x.Id);
                    table.CheckConstraint("CK_SecurityListingEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]");
                    table.ForeignKey(
                        name: "FK_SecurityListingEvidence_DataSources_SourceKey",
                        column: x => x.SourceKey,
                        principalTable: "DataSources",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecurityListingEvidence_Securities_SecurityId",
                        column: x => x.SecurityId,
                        principalTable: "Securities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IssuerClassificationEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassificationNodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveThrough = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssuerClassificationEvidence", x => x.Id);
                    table.CheckConstraint("CK_IssuerClassificationEvidence_Dates", "[EffectiveFrom] IS NULL OR [EffectiveThrough] IS NULL OR [EffectiveFrom] <= [EffectiveThrough]");
                    table.ForeignKey(
                        name: "FK_IssuerClassificationEvidence_ClassificationNodes_ClassificationNodeId",
                        column: x => x.ClassificationNodeId,
                        principalTable: "ClassificationNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IssuerClassificationEvidence_DataSources_SourceKey",
                        column: x => x.SourceKey,
                        principalTable: "DataSources",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IssuerClassificationEvidence_Issuers_IssuerId",
                        column: x => x.IssuerId,
                        principalTable: "Issuers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassificationNodes_SchemeId_Code",
                table: "ClassificationNodes",
                columns: new[] { "SchemeId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassificationNodes_SchemeId_ParentId",
                table: "ClassificationNodes",
                columns: new[] { "SchemeId", "ParentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassificationSchemes_SourceKey_Name_Version",
                table: "ClassificationSchemes",
                columns: new[] { "SourceKey", "Name", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuerClassificationEvidence_ClassificationNodeId",
                table: "IssuerClassificationEvidence",
                column: "ClassificationNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_IssuerClassificationEvidence_IssuerId_EffectiveFrom_EffectiveThrough",
                table: "IssuerClassificationEvidence",
                columns: new[] { "IssuerId", "EffectiveFrom", "EffectiveThrough" });

            migrationBuilder.CreateIndex(
                name: "IX_IssuerClassificationEvidence_SourceKey",
                table: "IssuerClassificationEvidence",
                column: "SourceKey");

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceIdentifierEvidence_IdentifierType_Value_EffectiveFrom_EffectiveThrough",
                table: "ReferenceIdentifierEvidence",
                columns: new[] { "IdentifierType", "Value", "EffectiveFrom", "EffectiveThrough" });

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceIdentifierEvidence_IssuerId",
                table: "ReferenceIdentifierEvidence",
                column: "IssuerId");

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceIdentifierEvidence_SecurityId",
                table: "ReferenceIdentifierEvidence",
                column: "SecurityId");

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceIdentifierEvidence_SourceKey",
                table: "ReferenceIdentifierEvidence",
                column: "SourceKey");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityIssuerEvidence_IssuerId",
                table: "SecurityIssuerEvidence",
                column: "IssuerId");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityIssuerEvidence_SecurityId_EffectiveFrom_EffectiveThrough",
                table: "SecurityIssuerEvidence",
                columns: new[] { "SecurityId", "EffectiveFrom", "EffectiveThrough" });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityIssuerEvidence_SourceKey",
                table: "SecurityIssuerEvidence",
                column: "SourceKey");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityListingEvidence_Exchange_Ticker_EffectiveFrom_EffectiveThrough",
                table: "SecurityListingEvidence",
                columns: new[] { "Exchange", "Ticker", "EffectiveFrom", "EffectiveThrough" });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityListingEvidence_SecurityId",
                table: "SecurityListingEvidence",
                column: "SecurityId");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityListingEvidence_SourceKey",
                table: "SecurityListingEvidence",
                column: "SourceKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IssuerClassificationEvidence");

            migrationBuilder.DropTable(
                name: "ReferenceIdentifierEvidence");

            migrationBuilder.DropTable(
                name: "SecurityIssuerEvidence");

            migrationBuilder.DropTable(
                name: "SecurityListingEvidence");

            migrationBuilder.DropTable(
                name: "ClassificationNodes");

            migrationBuilder.DropTable(
                name: "Issuers");

            migrationBuilder.DropTable(
                name: "Securities");

            migrationBuilder.DropTable(
                name: "ClassificationSchemes");
        }
    }
}
