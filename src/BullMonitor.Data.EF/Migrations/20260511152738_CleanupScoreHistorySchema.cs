using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class CleanupScoreHistorySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rename FourPillarFoundationScore → FoundationScore (preserve existing data)
            migrationBuilder.RenameColumn(
                name: "FourPillarFoundationScore",
                table: "StockScoreHistory",
                newName: "FoundationScore");

            // Drop 14 flat sub-pillar columns (replaced by JSON breakdowns)
            migrationBuilder.DropColumn(name: "CompetitivePositionScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "EarningsProofScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "EstimateRevisionsScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "FinancialHealthScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "FreshCatalystsScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "InstitutionalRecognitionScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "PriceLagDetectionScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "ProfitabilityScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "QuarterlyMomentumScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "RiskLevelScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "SentimentShiftScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "SmartMoneyPositioningScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "TechnicalConfirmationScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "TrendHealthScore", table: "StockScoreHistory");
            migrationBuilder.DropColumn(name: "VolumeDynamicsScore", table: "StockScoreHistory");

            // Add per-pillar JSON breakdown columns
            migrationBuilder.AddColumn<string>(name: "FoundationBreakdown", table: "StockScoreHistory", type: "nvarchar(max)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "TrajectoryBreakdown", table: "StockScoreHistory", type: "nvarchar(max)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "TimingBreakdown", table: "StockScoreHistory", type: "nvarchar(max)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "EnvironmentBreakdown", table: "StockScoreHistory", type: "nvarchar(max)", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnvironmentBreakdown",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FoundationBreakdown",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TimingBreakdown",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TrajectoryBreakdown",
                table: "StockScoreHistory");

            migrationBuilder.RenameColumn(
                name: "FoundationScore",
                table: "StockScoreHistory",
                newName: "FourPillarFoundationScore");

            migrationBuilder.AddColumn<double>(
                name: "CompetitivePositionScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EarningsProofScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EstimateRevisionsScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "FinancialHealthScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "FourPillarFoundationScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "FreshCatalystsScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "InstitutionalRecognitionScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "PriceLagDetectionScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ProfitabilityScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "QuarterlyMomentumScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "RiskLevelScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SentimentShiftScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SmartMoneyPositioningScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TechnicalConfirmationScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TrendHealthScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "VolumeDynamicsScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);
        }
    }
}
