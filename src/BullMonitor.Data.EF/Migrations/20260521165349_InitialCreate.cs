using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BullMonitor.Data.EF.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Currencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    DecimalPlaces = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Currencies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExchangeRateHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    UsdToEur = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    EurToUsd = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExchangeRateHistory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MacroIndicators",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SeriesId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Value = table.Column<double>(type: "float(18)", precision: 18, scale: 6, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MacroIndicators", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sectors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sectors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StockMarkets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DefaultCurrencyId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockMarkets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockMarkets_Currencies_DefaultCurrencyId",
                        column: x => x.DefaultCurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Industries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SectorId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Industries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Industries_Sectors_SectorId",
                        column: x => x.SectorId,
                        principalTable: "Sectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Stocks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Symbol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Isin = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StockMarketId = table.Column<int>(type: "int", nullable: false),
                    CurrencyId = table.Column<int>(type: "int", nullable: false),
                    IndustryId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Stocks_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Stocks_Industries_IndustryId",
                        column: x => x.IndustryId,
                        principalTable: "Industries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Stocks_StockMarkets_StockMarketId",
                        column: x => x.StockMarketId,
                        principalTable: "StockMarkets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EdgarFundamentals",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Cik = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Concept = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: true),
                    Value = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: true),
                    FiscalPeriod = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Form = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EdgarFundamentals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EdgarFundamentals_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FinraShortInterest",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SettlementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CurrentShortPositionQuantity = table.Column<long>(type: "bigint", nullable: true),
                    PreviousShortPositionQuantity = table.Column<long>(type: "bigint", nullable: true),
                    AverageDailyVolumeQuantity = table.Column<long>(type: "bigint", nullable: true),
                    DaysToCoverQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ChangePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MarketClassCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraShortInterest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraShortInterest_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FinraShortVolumeDaily",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    TradeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShortParQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TotalParQuantity = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ShortVolumeRatio = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraShortVolumeDaily", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraShortVolumeDaily_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FinraThresholdList",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    TradeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RegShoThresholdFlag = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Rule4320Flag = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    ThresholdListFlag = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    MarketClassCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinraThresholdList", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinraThresholdList_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FinvizSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ForwardPeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PegRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PriceToBook = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PriceToSales = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MarketCap = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: true),
                    EpsThisYearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsNextYearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsNext5YearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsPast5YearGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsYoyTtmGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsQoqGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsSurprisePercent = table.Column<double>(type: "float", nullable: true),
                    SalesYoyTtmGrowth = table.Column<double>(type: "float", nullable: true),
                    SalesQoqGrowth = table.Column<double>(type: "float", nullable: true),
                    SalesSurprisePercent = table.Column<double>(type: "float", nullable: true),
                    GrossMargin = table.Column<double>(type: "float", nullable: true),
                    OperatingMargin = table.Column<double>(type: "float", nullable: true),
                    ProfitMargin = table.Column<double>(type: "float", nullable: true),
                    ReturnOnAssets = table.Column<double>(type: "float", nullable: true),
                    ReturnOnEquity = table.Column<double>(type: "float", nullable: true),
                    ReturnOnInvestedCapital = table.Column<double>(type: "float", nullable: true),
                    DebtToEquity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LtDebtToEquity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    QuickRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CurrentRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    DividendYieldTtm = table.Column<double>(type: "float", nullable: true),
                    PayoutRatio = table.Column<double>(type: "float", nullable: true),
                    AnalystRecommendation = table.Column<double>(type: "float", nullable: true),
                    AnalystTargetPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ShortFloat = table.Column<double>(type: "float", nullable: true),
                    ShortRatio = table.Column<double>(type: "float", nullable: true),
                    ShortInterest = table.Column<long>(type: "bigint", nullable: true),
                    InsiderOwnership = table.Column<double>(type: "float", nullable: true),
                    InstitutionalOwnership = table.Column<double>(type: "float", nullable: true),
                    InsiderTransaction = table.Column<double>(type: "float", nullable: true),
                    Beta = table.Column<double>(type: "float", nullable: true),
                    Atr14 = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Rsi14 = table.Column<double>(type: "float", nullable: true),
                    Sma20Distance = table.Column<double>(type: "float", nullable: true),
                    Sma50Distance = table.Column<double>(type: "float", nullable: true),
                    Sma200Distance = table.Column<double>(type: "float", nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ChangePercent = table.Column<double>(type: "float", nullable: true),
                    Volume = table.Column<long>(type: "bigint", nullable: true),
                    AverageVolume = table.Column<long>(type: "bigint", nullable: true),
                    RelativeVolume = table.Column<double>(type: "float", nullable: true),
                    FiftyTwoWeekHigh = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FiftyTwoWeekLow = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FiftyTwoWeekHighDistance = table.Column<double>(type: "float", nullable: true),
                    FiftyTwoWeekLowDistance = table.Column<double>(type: "float", nullable: true),
                    PerfWeek = table.Column<double>(type: "float", nullable: true),
                    PerfMonth = table.Column<double>(type: "float", nullable: true),
                    PerfQuarter = table.Column<double>(type: "float", nullable: true),
                    PerfHalfYear = table.Column<double>(type: "float", nullable: true),
                    PerfYtd = table.Column<double>(type: "float", nullable: true),
                    PerfYear = table.Column<double>(type: "float", nullable: true),
                    Perf3Year = table.Column<double>(type: "float", nullable: true),
                    Perf5Year = table.Column<double>(type: "float", nullable: true),
                    EarningsDate = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinvizSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinvizSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockPrices",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Open = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    High = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Low = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Close = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    AdjustedClose = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Volume = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockPrices", x => x.Id);
                    table.CheckConstraint("CK_StockPrice_High_GreaterOrEqual_Low", "[High] >= [Low]");
                    table.CheckConstraint("CK_StockPrice_Prices_Positive", "[High] > 0 AND [Low] >= 0 AND [Open] >= 0 AND [Close] > 0");
                    table.CheckConstraint("CK_StockPrice_Volume_NonNegative", "[Volume] >= 0");
                    table.ForeignKey(
                        name: "FK_StockPrices_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockProviderAvailabilities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsKnown = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LastUnavailableAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockProviderAvailabilities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockProviderAvailabilities_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockScoreHistory",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SnapshotDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FoundationScore = table.Column<double>(type: "float", nullable: true),
                    CurrentSignalScore = table.Column<double>(type: "float", nullable: true),
                    SignalMomentumScore = table.Column<double>(type: "float", nullable: true),
                    RelativePositioningScore = table.Column<double>(type: "float", nullable: true),
                    FinalScore = table.Column<double>(type: "float", nullable: true),
                    FoundationBreakdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CurrentSignalBreakdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SignalMomentumBreakdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RelativePositioningBreakdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FoundationVelocity = table.Column<double>(type: "float", nullable: true),
                    CurrentSignalVelocity = table.Column<double>(type: "float", nullable: true),
                    SignalMomentumVelocity = table.Column<double>(type: "float", nullable: true),
                    RelativePositioningVelocity = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockScoreHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockScoreHistory_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockTransactions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    PricePerShare = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TransactionDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsdEurRate = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EntryOverallScore = table.Column<double>(type: "float", nullable: true),
                    EntryRank = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockTransactions_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksAnalystRatings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RatingDate = table.Column<DateOnly>(type: "date", nullable: false),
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
                name: "TipRanksConsensusSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    IsTopAnalysts = table.Column<bool>(type: "bit", nullable: false),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    HoldCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false),
                    StrongBuyCount = table.Column<int>(type: "int", nullable: false),
                    StrongSellCount = table.Column<int>(type: "int", nullable: false),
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

            migrationBuilder.CreateTable(
                name: "TipRanksDividends",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PayDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Yield = table.Column<double>(type: "float", nullable: true),
                    Frequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksDividends", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksDividends_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksDrugPipelineEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Condition = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Stage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    StudyName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksDrugPipelineEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksDrugPipelineEntries_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksEarningsRecords",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: false),
                    FiscalQuarter = table.Column<int>(type: "int", nullable: false),
                    ReportedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EpsEstimate = table.Column<double>(type: "float", nullable: true),
                    EpsActual = table.Column<double>(type: "float", nullable: true),
                    EpsSurprisePercent = table.Column<double>(type: "float(10)", precision: 10, scale: 6, nullable: true),
                    RevenueEstimate = table.Column<double>(type: "float", nullable: true),
                    RevenueActual = table.Column<double>(type: "float", nullable: true),
                    RevenueSurprisePercent = table.Column<double>(type: "float(10)", precision: 10, scale: 6, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksEarningsRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksEarningsRecords_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksHedgeFundActivity",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalHolders = table.Column<int>(type: "int", nullable: true),
                    HoldersChange = table.Column<int>(type: "int", nullable: true),
                    TotalShares = table.Column<long>(type: "bigint", nullable: true),
                    SharesChange = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksHedgeFundActivity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksHedgeFundActivity_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksInsiderMonthlySummaries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    BuyCount = table.Column<int>(type: "int", nullable: false),
                    SellCount = table.Column<int>(type: "int", nullable: false),
                    BuyAmount = table.Column<long>(type: "bigint", nullable: false),
                    SellAmount = table.Column<long>(type: "bigint", nullable: false),
                    InformativeBuyCount = table.Column<int>(type: "int", nullable: false),
                    InformativeSellCount = table.Column<int>(type: "int", nullable: false),
                    InformativeBuyAmount = table.Column<long>(type: "bigint", nullable: false),
                    InformativeSellAmount = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksInsiderMonthlySummaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksInsiderMonthlySummaries_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksInsiderTransactions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TransactionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TransactionType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SharesAmount = table.Column<long>(type: "bigint", nullable: true),
                    InsiderName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    InsiderRole = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksInsiderTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksInsiderTransactions_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksKpis",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    KpiGroup = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MetricName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DataType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(24,4)", precision: 24, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksKpis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksKpis_Stocks_StockId",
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

            migrationBuilder.CreateTable(
                name: "TipRanksOptionsActivity",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    PutCallRatio = table.Column<double>(type: "float", nullable: true),
                    CallVolume = table.Column<long>(type: "bigint", nullable: true),
                    PutVolume = table.Column<long>(type: "bigint", nullable: true),
                    ImpliedVolatility = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksOptionsActivity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksOptionsActivity_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksQuarterlyRatios",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    FiscalYear = table.Column<int>(type: "int", nullable: false),
                    FiscalPeriod = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    GrossProfitMargin = table.Column<double>(type: "float", nullable: true),
                    OperatingProfitMargin = table.Column<double>(type: "float", nullable: true),
                    NetProfitMargin = table.Column<double>(type: "float", nullable: true),
                    EbitdaMargin = table.Column<double>(type: "float", nullable: true),
                    EbitMargin = table.Column<double>(type: "float", nullable: true),
                    ReturnOnEquity = table.Column<double>(type: "float", nullable: true),
                    ReturnOnAssets = table.Column<double>(type: "float", nullable: true),
                    ReturnOnInvestedCapital = table.Column<double>(type: "float", nullable: true),
                    ReturnOnCapitalEmployed = table.Column<double>(type: "float", nullable: true),
                    ReturnOnTangibleAssets = table.Column<double>(type: "float", nullable: true),
                    FreeCashFlowPerShare = table.Column<double>(type: "float", nullable: true),
                    OperatingCashFlowPerShare = table.Column<double>(type: "float", nullable: true),
                    FreeCashFlowYield = table.Column<double>(type: "float", nullable: true),
                    IncomeQuality = table.Column<double>(type: "float", nullable: true),
                    FreeCashFlowOperatingCashFlowRatio = table.Column<double>(type: "float", nullable: true),
                    DebtToEquityRatio = table.Column<double>(type: "float", nullable: true),
                    DebtToAssetsRatio = table.Column<double>(type: "float", nullable: true),
                    CurrentRatio = table.Column<double>(type: "float", nullable: true),
                    QuickRatio = table.Column<double>(type: "float", nullable: true),
                    InterestCoverageRatio = table.Column<double>(type: "float", nullable: true),
                    NetDebtToEbitda = table.Column<double>(type: "float", nullable: true),
                    AssetTurnover = table.Column<double>(type: "float", nullable: true),
                    ReceivablesTurnover = table.Column<double>(type: "float", nullable: true),
                    InventoryTurnover = table.Column<double>(type: "float", nullable: true),
                    CashConversionCycle = table.Column<double>(type: "float", nullable: true),
                    PriceToEarningsRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToSalesRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToBookRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToFreeCashFlowRatio = table.Column<double>(type: "float", nullable: true),
                    EvToEbitda = table.Column<double>(type: "float", nullable: true),
                    EvToSales = table.Column<double>(type: "float", nullable: true),
                    EarningsYield = table.Column<double>(type: "float", nullable: true),
                    RevenuePerShare = table.Column<double>(type: "float", nullable: true),
                    NetIncomePerShare = table.Column<double>(type: "float", nullable: true),
                    ShareholdersEquityPerShare = table.Column<double>(type: "float", nullable: true),
                    TangibleBookValuePerShare = table.Column<double>(type: "float", nullable: true),
                    ResearchAndDevelopmentToRevenue = table.Column<double>(type: "float", nullable: true),
                    StockBasedCompensationToRevenue = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksQuarterlyRatios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksQuarterlyRatios_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TipRanksRatings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    RatingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SmartScore = table.Column<int>(type: "int", nullable: true),
                    AnalystBuyCount = table.Column<int>(type: "int", nullable: true),
                    AnalystHoldCount = table.Column<int>(type: "int", nullable: true),
                    AnalystSellCount = table.Column<int>(type: "int", nullable: true),
                    AnalystConsensusLabel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AnalystPriceTarget = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AnalystUpsidePercent = table.Column<double>(type: "float", nullable: true),
                    AnalystHighPriceTarget = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    AnalystLowPriceTarget = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    BestAnalystBuyCount = table.Column<int>(type: "int", nullable: true),
                    BestAnalystHoldCount = table.Column<int>(type: "int", nullable: true),
                    BestAnalystSellCount = table.Column<int>(type: "int", nullable: true),
                    BestAnalystConsensusLabel = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BestAnalystPriceTarget = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    BestAnalystUpsidePercent = table.Column<double>(type: "float", nullable: true),
                    BestAnalystHighPriceTarget = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    BestAnalystLowPriceTarget = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    AiScore = table.Column<int>(type: "int", nullable: true),
                    AiRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AiFinancialScore = table.Column<int>(type: "int", nullable: true),
                    AiTechnicalScore = table.Column<int>(type: "int", nullable: true),
                    AiValuationScore = table.Column<int>(type: "int", nullable: true),
                    AiEarningsCallScore = table.Column<int>(type: "int", nullable: true),
                    TechnicalScore = table.Column<int>(type: "int", nullable: true),
                    TechnicalRating = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TechnicalMomentum12M = table.Column<double>(type: "float", nullable: true),
                    TechnicalSma21 = table.Column<double>(type: "float", nullable: true),
                    TechnicalSma50 = table.Column<double>(type: "float", nullable: true),
                    TechnicalSma200 = table.Column<double>(type: "float", nullable: true),
                    FundamentalScore = table.Column<double>(type: "float", nullable: true),
                    Pe = table.Column<double>(type: "float", nullable: true),
                    PegRatio = table.Column<double>(type: "float", nullable: true),
                    PriceToBook = table.Column<double>(type: "float", nullable: true),
                    PriceToSales = table.Column<double>(type: "float", nullable: true),
                    Yield = table.Column<double>(type: "float", nullable: true),
                    MarketCap = table.Column<long>(type: "bigint", nullable: true),
                    ReturnOnEquity = table.Column<double>(type: "float", nullable: true),
                    RevenueGrowth = table.Column<double>(type: "float", nullable: true),
                    NewsSentimentScore = table.Column<double>(type: "float", nullable: true),
                    NewsSentimentLabel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    NewsBuzzRatio = table.Column<double>(type: "float", nullable: true),
                    BloggerSignal = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BloggerPositiveCount = table.Column<int>(type: "int", nullable: true),
                    BloggerNegativeCount = table.Column<int>(type: "int", nullable: true),
                    BloggerRatioPositive = table.Column<double>(type: "float", nullable: true),
                    InvestorScore = table.Column<double>(type: "float", nullable: true),
                    InvestorSentiment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    InvestorHolding = table.Column<int>(type: "int", nullable: true),
                    InvestorChange7Days = table.Column<double>(type: "float", nullable: true),
                    InvestorChange30Days = table.Column<double>(type: "float", nullable: true),
                    InsiderBuyCount3M = table.Column<int>(type: "int", nullable: true),
                    InsiderSellCount3M = table.Column<int>(type: "int", nullable: true),
                    InsiderBuyersCount3M = table.Column<int>(type: "int", nullable: true),
                    InsiderSellersCount3M = table.Column<int>(type: "int", nullable: true),
                    EpsGrowth = table.Column<double>(type: "float", nullable: true),
                    EpsTtm = table.Column<double>(type: "float", nullable: true),
                    YieldForward = table.Column<double>(type: "float", nullable: true),
                    PayoutRatio = table.Column<double>(type: "float", nullable: true),
                    EnterpriseValue = table.Column<long>(type: "bigint", nullable: true),
                    PriceFreeCashFlowRatio = table.Column<double>(type: "float", nullable: true),
                    Beta = table.Column<double>(type: "float", nullable: true),
                    TechnicalRsi14 = table.Column<double>(type: "float", nullable: true),
                    TechnicalMacdLine = table.Column<double>(type: "float", nullable: true),
                    TechnicalMacdSignal = table.Column<double>(type: "float", nullable: true),
                    TechnicalBollingerUpper = table.Column<double>(type: "float", nullable: true),
                    TechnicalBollingerLower = table.Column<double>(type: "float", nullable: true),
                    TechnicalBuyCount = table.Column<int>(type: "int", nullable: true),
                    TechnicalNeutralCount = table.Column<int>(type: "int", nullable: true),
                    TechnicalSellCount = table.Column<int>(type: "int", nullable: true),
                    StatNetMargin = table.Column<double>(type: "float", nullable: true),
                    StatGrossMargin = table.Column<double>(type: "float", nullable: true),
                    StatOperatingMargin = table.Column<double>(type: "float", nullable: true),
                    StatDebtToEquity = table.Column<double>(type: "float", nullable: true),
                    StatCurrentRatio = table.Column<double>(type: "float", nullable: true),
                    StatReturnOnAssets = table.Column<double>(type: "float", nullable: true),
                    ShortInterestPercent = table.Column<decimal>(type: "decimal(8,6)", precision: 8, scale: 6, nullable: true),
                    ShortRatioDays = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipRanksRatings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipRanksRatings_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ZacksSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    SyncDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ZacksRank = table.Column<byte>(type: "tinyint", nullable: true),
                    ZacksRankText = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Last = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PreviousClose = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Change = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ChangePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Volume = table.Column<long>(type: "bigint", nullable: true),
                    ForwardPeRatio = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    TrailingEps = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    DividendYield = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MarketCap = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: true),
                    FiftyTwoWeekHigh = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FiftyTwoWeekLow = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Volatility = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    EpsCurrentYearEstimate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EpsNextYearEstimate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EpsLatestSurprise = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    NextEarningsDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExDividendDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DividendPerShare = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    DividendFrequency = table.Column<int>(type: "int", nullable: true),
                    AfterHoursPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterHoursChangePercent = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZacksSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ZacksSnapshots_Stocks_StockId",
                        column: x => x.StockId,
                        principalTable: "Stocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_Code",
                table: "Currencies",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EdgarFundamental_Unique_Per_Fact",
                table: "EdgarFundamentals",
                columns: new[] { "StockId", "Concept", "PeriodEnd", "Form" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EdgarFundamentals_StockId_Concept_PeriodEnd",
                table: "EdgarFundamentals",
                columns: new[] { "StockId", "Concept", "PeriodEnd" });

            migrationBuilder.CreateIndex(
                name: "IX_EdgarFundamentals_SyncDate",
                table: "EdgarFundamentals",
                column: "SyncDate");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRateHistory_Date",
                table: "ExchangeRateHistory",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinraShortInterest_Unique_Per_Stock_Date",
                table: "FinraShortInterest",
                columns: new[] { "StockId", "SettlementDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinraShortVolumeDaily_Unique_Per_Stock_Date",
                table: "FinraShortVolumeDaily",
                columns: new[] { "StockId", "TradeDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinraThresholdList_Unique_Per_Stock_Date",
                table: "FinraThresholdList",
                columns: new[] { "StockId", "TradeDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshot_Unique_Per_Stock_Date",
                table: "FinvizSnapshots",
                columns: new[] { "StockId", "SyncDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_AnalystRecommendation",
                table: "FinvizSnapshots",
                column: "AnalystRecommendation");

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_Rsi14",
                table: "FinvizSnapshots",
                column: "Rsi14");

            migrationBuilder.CreateIndex(
                name: "IX_FinvizSnapshots_SyncDate",
                table: "FinvizSnapshots",
                column: "SyncDate");

            migrationBuilder.CreateIndex(
                name: "IX_Industries_Code",
                table: "Industries",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Industries_SectorId_Name",
                table: "Industries",
                columns: new[] { "SectorId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_MacroIndicator_SeriesId_Date",
                table: "MacroIndicators",
                columns: new[] { "SeriesId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sectors_Code",
                table: "Sectors",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sectors_Name",
                table: "Sectors",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_StockMarkets_Code",
                table: "StockMarkets",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMarkets_DefaultCurrencyId",
                table: "StockMarkets",
                column: "DefaultCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_StockPrices_Date",
                table: "StockPrices",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_StockPrices_StockId_Date",
                table: "StockPrices",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockProviderAvailabilities_StockId_ProviderName",
                table: "StockProviderAvailabilities",
                columns: new[] { "StockId", "ProviderName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_CurrencyId",
                table: "Stocks",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_IndustryId",
                table: "Stocks",
                column: "IndustryId");

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_Isin",
                table: "Stocks",
                column: "Isin");

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_StockMarketId",
                table: "Stocks",
                column: "StockMarketId");

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_Symbol_StockMarketId",
                table: "Stocks",
                columns: new[] { "Symbol", "StockMarketId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_FinalScore",
                table: "StockScoreHistory",
                column: "FinalScore");

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_SnapshotDate",
                table: "StockScoreHistory",
                column: "SnapshotDate");

            migrationBuilder.CreateIndex(
                name: "IX_StockScoreHistory_StockId_SnapshotDate",
                table: "StockScoreHistory",
                columns: new[] { "StockId", "SnapshotDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransaction_Stock_Date",
                table: "StockTransactions",
                columns: new[] { "StockId", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransactions_TransactionDate",
                table: "StockTransactions",
                column: "TransactionDate");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksAnalystRating_AnalystName_RatingDate",
                table: "TipRanksAnalystRatings",
                columns: new[] { "AnalystName", "RatingDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksAnalystRating_ExternalId",
                table: "TipRanksAnalystRatings",
                column: "ExternalId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksAnalystRatings_StockId_RatingDate",
                table: "TipRanksAnalystRatings",
                columns: new[] { "StockId", "RatingDate" });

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
                name: "IX_TipRanksConsensusSnapshot_Unique_Per_Stock_Date_Series",
                table: "TipRanksConsensusSnapshots",
                columns: new[] { "StockId", "Date", "IsTopAnalysts" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksConsensusSnapshots_StockId",
                table: "TipRanksConsensusSnapshots",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDividend_Unique_Per_Stock_ExDate",
                table: "TipRanksDividends",
                columns: new[] { "StockId", "ExDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDividends_StockId",
                table: "TipRanksDividends",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDrugPipelineEntries_StockId",
                table: "TipRanksDrugPipelineEntries",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksDrugPipelineEntry_Unique_Per_Stock_Name_Stage",
                table: "TipRanksDrugPipelineEntries",
                columns: new[] { "StockId", "Name", "Stage" });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksEarningsRecord_Unique_Per_Stock_FY_FQ",
                table: "TipRanksEarningsRecords",
                columns: new[] { "StockId", "FiscalYear", "FiscalQuarter" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksEarningsRecords_StockId",
                table: "TipRanksEarningsRecords",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksHedgeFundActivity_StockId",
                table: "TipRanksHedgeFundActivity",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksHedgeFundActivity_Unique_Per_Stock_Date",
                table: "TipRanksHedgeFundActivity",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksInsiderMonthlySummaries_StockId_Date",
                table: "TipRanksInsiderMonthlySummaries",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksInsiderTransaction_ExternalId",
                table: "TipRanksInsiderTransactions",
                column: "ExternalId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksInsiderTransactions_StockId_TransactionDate",
                table: "TipRanksInsiderTransactions",
                columns: new[] { "StockId", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksKpis_StockId_Group_Metric_Date",
                table: "TipRanksKpis",
                columns: new[] { "StockId", "KpiGroup", "MetricName", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksMediaCoverages_StockId_Date",
                table: "TipRanksMediaCoverages",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksOptionsActivity_StockId",
                table: "TipRanksOptionsActivity",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksOptionsActivity_Unique_Per_Stock_Date",
                table: "TipRanksOptionsActivity",
                columns: new[] { "StockId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksQuarterlyRatios_StockId_FY_FP",
                table: "TipRanksQuarterlyRatios",
                columns: new[] { "StockId", "FiscalYear", "FiscalPeriod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRating_Unique_Per_Stock_Date",
                table: "TipRanksRatings",
                columns: new[] { "StockId", "RatingDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_AiScore",
                table: "TipRanksRatings",
                column: "AiScore");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_RatingDate",
                table: "TipRanksRatings",
                column: "RatingDate");

            migrationBuilder.CreateIndex(
                name: "IX_TipRanksRatings_SmartScore",
                table: "TipRanksRatings",
                column: "SmartScore");

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshot_Unique_Per_Stock_Date",
                table: "ZacksSnapshots",
                columns: new[] { "StockId", "SyncDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshots_SyncDate",
                table: "ZacksSnapshots",
                column: "SyncDate");

            migrationBuilder.CreateIndex(
                name: "IX_ZacksSnapshots_ZacksRank",
                table: "ZacksSnapshots",
                column: "ZacksRank");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EdgarFundamentals");

            migrationBuilder.DropTable(
                name: "ExchangeRateHistory");

            migrationBuilder.DropTable(
                name: "FinraShortInterest");

            migrationBuilder.DropTable(
                name: "FinraShortVolumeDaily");

            migrationBuilder.DropTable(
                name: "FinraThresholdList");

            migrationBuilder.DropTable(
                name: "FinvizSnapshots");

            migrationBuilder.DropTable(
                name: "MacroIndicators");

            migrationBuilder.DropTable(
                name: "StockPrices");

            migrationBuilder.DropTable(
                name: "StockProviderAvailabilities");

            migrationBuilder.DropTable(
                name: "StockScoreHistory");

            migrationBuilder.DropTable(
                name: "StockTransactions");

            migrationBuilder.DropTable(
                name: "TipRanksAnalystRatings");

            migrationBuilder.DropTable(
                name: "TipRanksBloggerPosts");

            migrationBuilder.DropTable(
                name: "TipRanksBuybacks");

            migrationBuilder.DropTable(
                name: "TipRanksConsensusSnapshots");

            migrationBuilder.DropTable(
                name: "TipRanksDividends");

            migrationBuilder.DropTable(
                name: "TipRanksDrugPipelineEntries");

            migrationBuilder.DropTable(
                name: "TipRanksEarningsRecords");

            migrationBuilder.DropTable(
                name: "TipRanksHedgeFundActivity");

            migrationBuilder.DropTable(
                name: "TipRanksInsiderMonthlySummaries");

            migrationBuilder.DropTable(
                name: "TipRanksInsiderTransactions");

            migrationBuilder.DropTable(
                name: "TipRanksKpis");

            migrationBuilder.DropTable(
                name: "TipRanksMediaCoverages");

            migrationBuilder.DropTable(
                name: "TipRanksOptionsActivity");

            migrationBuilder.DropTable(
                name: "TipRanksQuarterlyRatios");

            migrationBuilder.DropTable(
                name: "TipRanksRatings");

            migrationBuilder.DropTable(
                name: "ZacksSnapshots");

            migrationBuilder.DropTable(
                name: "Stocks");

            migrationBuilder.DropTable(
                name: "Industries");

            migrationBuilder.DropTable(
                name: "StockMarkets");

            migrationBuilder.DropTable(
                name: "Sectors");

            migrationBuilder.DropTable(
                name: "Currencies");
        }
    }
}
