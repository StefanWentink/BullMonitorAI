using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Mi
{
    /// <inheritdoc />
    public partial class FourPillarHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "CompetitivePositionScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ConvictionScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EarningsProofScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EnvironmentScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EnvironmentVelocity",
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
                name: "FoundationVelocity",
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
                name: "TimingScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TimingVelocity",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TrajectoryScore",
                table: "StockScoreHistory",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TrajectoryVelocity",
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompetitivePositionScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "ConvictionScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "EarningsProofScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "EnvironmentScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "EnvironmentVelocity",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "EstimateRevisionsScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FinancialHealthScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FoundationVelocity",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FourPillarFoundationScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "FreshCatalystsScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "InstitutionalRecognitionScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "PriceLagDetectionScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "ProfitabilityScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "QuarterlyMomentumScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "RiskLevelScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "SentimentShiftScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "SmartMoneyPositioningScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TimingScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TimingVelocity",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TrajectoryScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TrajectoryVelocity",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "TrendHealthScore",
                table: "StockScoreHistory");

            migrationBuilder.DropColumn(
                name: "VolumeDynamicsScore",
                table: "StockScoreHistory");
        }
    }
}
