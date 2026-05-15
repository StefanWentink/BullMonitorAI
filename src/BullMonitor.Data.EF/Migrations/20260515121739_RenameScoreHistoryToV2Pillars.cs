using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class RenameScoreHistoryToV2Pillars : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Use raw SQL with existence checks to handle partially-applied state
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_StockScoreHistory_ConvictionScore' AND object_id = OBJECT_ID('StockScoreHistory'))
                    DROP INDEX [IX_StockScoreHistory_ConvictionScore] ON [StockScoreHistory];

                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'TrajectoryScore')
                    EXEC sp_rename N'[StockScoreHistory].[TrajectoryScore]', N'CurrentSignalScore', 'COLUMN';
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'TrajectoryBreakdown')
                    EXEC sp_rename N'[StockScoreHistory].[TrajectoryBreakdown]', N'CurrentSignalBreakdown', 'COLUMN';
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'TrajectoryVelocity')
                    EXEC sp_rename N'[StockScoreHistory].[TrajectoryVelocity]', N'CurrentSignalVelocity', 'COLUMN';

                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'TimingScore')
                    EXEC sp_rename N'[StockScoreHistory].[TimingScore]', N'SignalMomentumScore', 'COLUMN';
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'TimingBreakdown')
                    EXEC sp_rename N'[StockScoreHistory].[TimingBreakdown]', N'SignalMomentumBreakdown', 'COLUMN';
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'TimingVelocity')
                    EXEC sp_rename N'[StockScoreHistory].[TimingVelocity]', N'SignalMomentumVelocity', 'COLUMN';

                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'EnvironmentScore')
                    EXEC sp_rename N'[StockScoreHistory].[EnvironmentScore]', N'RelativePositioningScore', 'COLUMN';
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'EnvironmentBreakdown')
                    EXEC sp_rename N'[StockScoreHistory].[EnvironmentBreakdown]', N'RelativePositioningBreakdown', 'COLUMN';
                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'EnvironmentVelocity')
                    EXEC sp_rename N'[StockScoreHistory].[EnvironmentVelocity]', N'RelativePositioningVelocity', 'COLUMN';

                IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('StockScoreHistory') AND name = 'ConvictionScore')
                    EXEC sp_rename N'[StockScoreHistory].[ConvictionScore]', N'FinalScore', 'COLUMN';

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_StockScoreHistory_FinalScore' AND object_id = OBJECT_ID('StockScoreHistory'))
                    CREATE INDEX [IX_StockScoreHistory_FinalScore] ON [StockScoreHistory] ([FinalScore]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockScoreHistory_FinalScore",
                table: "StockScoreHistory");

            migrationBuilder.RenameColumn(name: "CurrentSignalScore", table: "StockScoreHistory", newName: "TrajectoryScore");
            migrationBuilder.RenameColumn(name: "CurrentSignalBreakdown", table: "StockScoreHistory", newName: "TrajectoryBreakdown");
            migrationBuilder.RenameColumn(name: "CurrentSignalVelocity", table: "StockScoreHistory", newName: "TrajectoryVelocity");

            migrationBuilder.RenameColumn(name: "SignalMomentumScore", table: "StockScoreHistory", newName: "TimingScore");
            migrationBuilder.RenameColumn(name: "SignalMomentumBreakdown", table: "StockScoreHistory", newName: "TimingBreakdown");
            migrationBuilder.RenameColumn(name: "SignalMomentumVelocity", table: "StockScoreHistory", newName: "TimingVelocity");

            migrationBuilder.RenameColumn(name: "RelativePositioningScore", table: "StockScoreHistory", newName: "EnvironmentScore");
            migrationBuilder.RenameColumn(name: "RelativePositioningBreakdown", table: "StockScoreHistory", newName: "EnvironmentBreakdown");
            migrationBuilder.RenameColumn(name: "RelativePositioningVelocity", table: "StockScoreHistory", newName: "EnvironmentVelocity");

            migrationBuilder.RenameColumn(name: "FinalScore", table: "StockScoreHistory", newName: "ConvictionScore");

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_ConvictionScore",
                table: "StockScoreHistory",
                column: "ConvictionScore");
        }
    }
}
