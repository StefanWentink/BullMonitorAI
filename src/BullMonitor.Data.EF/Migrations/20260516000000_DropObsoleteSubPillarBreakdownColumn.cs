using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Migrations;

/// <inheritdoc />
public partial class DropObsoleteSubPillarBreakdownColumn : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // SubPillarBreakdown was a manually-added column that is no longer used.
        // The per-pillar breakdown columns (FoundationBreakdown, CurrentSignalBreakdown,
        // SignalMomentumBreakdown, RelativePositioningBreakdown) replaced it.
        migrationBuilder.Sql(
            """
            IF EXISTS (
                SELECT 1 FROM sys.columns
                WHERE object_id = OBJECT_ID(N'StockScoreHistory')
                AND name = N'SubPillarBreakdown'
            )
            ALTER TABLE [StockScoreHistory] DROP COLUMN [SubPillarBreakdown];
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF NOT EXISTS (
                SELECT 1 FROM sys.columns
                WHERE object_id = OBJECT_ID(N'StockScoreHistory')
                AND name = N'SubPillarBreakdown'
            )
            ALTER TABLE [StockScoreHistory] ADD [SubPillarBreakdown] nvarchar(max) NULL;
            """);
    }
}
