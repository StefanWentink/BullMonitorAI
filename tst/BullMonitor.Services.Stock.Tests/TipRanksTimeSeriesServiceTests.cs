using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Services.Stock.Services;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace BullMonitor.Services.Stock.Tests;

/// <summary>
/// Unit tests for <see cref="TipRanksTimeSeriesService"/>.
/// Validates the insert-new-only deduplication pattern: each Sync method must
/// query existing natural keys and only insert rows whose key is not yet present.
/// </summary>
public sealed class TipRanksTimeSeriesServiceTests
{
    private const int StockId = 42;

    // ── Mocks ─────────────────────────────────────────────────────────────────

    private readonly Mock<IEntityQuery<TipRanksAnalystRating>> _analystRatingQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksAnalystRating>> _analystRatingRepo = new();
    private readonly Mock<IEntityQuery<TipRanksConsensusSnapshot>> _consensusQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksConsensusSnapshot>> _consensusRepo = new();
    private readonly Mock<IEntityQuery<TipRanksEarningsRecord>> _earningsQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksEarningsRecord>> _earningsRepo = new();
    private readonly Mock<IEntityQuery<TipRanksInsiderTransaction>> _insiderQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksInsiderTransaction>> _insiderRepo = new();
    private readonly Mock<IEntityQuery<TipRanksHedgeFundActivity>> _hedgeFundQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksHedgeFundActivity>> _hedgeFundRepo = new();
    private readonly Mock<IEntityQuery<TipRanksDividend>> _dividendQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksDividend>> _dividendRepo = new();
    private readonly Mock<IEntityQuery<TipRanksOptionsActivity>> _optionsQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksOptionsActivity>> _optionsRepo = new();
    private readonly Mock<IEntityQuery<TipRanksDrugPipelineEntry>> _drugPipelineQuery = new();
    private readonly Mock<IEntityRepositoryService<TipRanksDrugPipelineEntry>> _drugPipelineRepo = new();
    private readonly Mock<ILogger<TipRanksTimeSeriesService>> _logger = new();

    private TipRanksTimeSeriesService BuildSut() => new(
        _analystRatingQuery.Object, _analystRatingRepo.Object,
        _consensusQuery.Object, _consensusRepo.Object,
        _earningsQuery.Object, _earningsRepo.Object,
        _insiderQuery.Object, _insiderRepo.Object,
        _hedgeFundQuery.Object, _hedgeFundRepo.Object,
        _dividendQuery.Object, _dividendRepo.Object,
        _optionsQuery.Object, _optionsRepo.Object,
        _drugPipelineQuery.Object, _drugPipelineRepo.Object,
        _logger.Object);

    // ── Analyst ratings ───────────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_AnalystRatings_InsertsOnlyNewExternalIds()
    {
        _analystRatingQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksAnalystRating, bool>>>(),
                It.IsAny<Expression<Func<TipRanksAnalystRating, string>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(["existing-id"]);

        SetupAllOtherQueriesEmpty(skipAnalystRating: true);

        var data = BuildData(ratingEvents:
        [
            MakeRatingEvent("existing-id"),
            MakeRatingEvent("new-id"),
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _analystRatingRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksAnalystRating>>(l =>
                l.Count == 1 && l[0].ExternalId == "new-id"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_AnalystRatings_SkipsEventWithNullExternalId()
    {
        _analystRatingQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksAnalystRating, bool>>>(),
                It.IsAny<Expression<Func<TipRanksAnalystRating, string>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        SetupAllOtherQueriesEmpty(skipAnalystRating: true);

        await BuildSut().SyncAsync(
            BuildData(ratingEvents: [MakeRatingEvent(null)]),
            StockId, CancellationToken.None);

        _analystRatingRepo.Verify(r => r.Insert(
            It.IsAny<List<TipRanksAnalystRating>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncAsync_AnalystRatings_EmptyIncoming_DoesNotQuery()
    {
        SetupAllOtherQueriesEmpty();

        await BuildSut().SyncAsync(BuildData(), StockId, CancellationToken.None);

        _analystRatingQuery.Verify(q => q.Get(
            It.IsAny<Expression<Func<TipRanksAnalystRating, bool>>>(),
            It.IsAny<Expression<Func<TipRanksAnalystRating, string>>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Consensus snapshots ───────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_ConsensusSnapshots_DeduplicatesByDateAndIsTopAnalysts()
    {
        var existingDate = new DateOnly(2025, 1, 1);

        _consensusQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksConsensusSnapshot, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TipRanksConsensusSnapshot
            {
                StockId = StockId, Date = existingDate, IsTopAnalysts = false,
            }]);

        SetupAllOtherQueriesEmpty(skipConsensus: true);

        var data = BuildData(consensusHistory:
        [
            MakeConsensusSnapshot(existingDate, isTopAnalysts: false),  // duplicate — skip
            MakeConsensusSnapshot(existingDate, isTopAnalysts: true),   // same date, diff flag → new
            MakeConsensusSnapshot(new DateOnly(2025, 2, 1), isTopAnalysts: false), // new date → new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _consensusRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksConsensusSnapshot>>(l => l.Count == 2),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_ConsensusSnapshots_EmptyIncoming_DoesNotQuery()
    {
        SetupAllOtherQueriesEmpty();

        await BuildSut().SyncAsync(BuildData(), StockId, CancellationToken.None);

        _consensusQuery.Verify(q => q.Get(
            It.IsAny<Expression<Func<TipRanksConsensusSnapshot, bool>>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Earnings records ──────────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_Earnings_DeduplicatesByFiscalYearAndQuarter()
    {
        _earningsQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksEarningsRecord, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TipRanksEarningsRecord
            {
                StockId = StockId, FiscalYear = 2024, FiscalQuarter = 4,
            }]);

        SetupAllOtherQueriesEmpty(skipEarnings: true);

        var data = BuildData(earningsCalendar:
        [
            MakeEarnings(2024, 4),  // duplicate — skip
            MakeEarnings(2025, 1),  // new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _earningsRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksEarningsRecord>>(l =>
                l.Count == 1 && l[0].FiscalYear == 2025 && l[0].FiscalQuarter == 1),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_Earnings_SkipsEntriesWithNullFiscalYearOrQuarter()
    {
        _earningsQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksEarningsRecord, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        SetupAllOtherQueriesEmpty(skipEarnings: true);

        var data = BuildData(earningsCalendar:
        [
            new EarningsRecordData { Symbol = "X", FiscalYear = null, FiscalQuarter = 1 },
            new EarningsRecordData { Symbol = "X", FiscalYear = 2025, FiscalQuarter = null },
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _earningsRepo.Verify(r => r.Insert(
            It.IsAny<List<TipRanksEarningsRecord>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Insider transactions ──────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_InsiderTransactions_DeduplicatesByExternalId()
    {
        _insiderQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksInsiderTransaction, bool>>>(),
                It.IsAny<Expression<Func<TipRanksInsiderTransaction, string>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(["txn-001"]);

        SetupAllOtherQueriesEmpty(skipInsider: true);

        var data = BuildData(insiderTransactions:
        [
            MakeInsider("txn-001"),  // duplicate
            MakeInsider("txn-002"),  // new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _insiderRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksInsiderTransaction>>(l =>
                l.Count == 1 && l[0].ExternalId == "txn-002"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Hedge-fund activity ───────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_HedgeFundActivity_DeduplicatesByDate()
    {
        var existingDate = new DateOnly(2025, 3, 31);

        _hedgeFundQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksHedgeFundActivity, bool>>>(),
                It.IsAny<Expression<Func<TipRanksHedgeFundActivity, DateOnly>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([existingDate]);

        SetupAllOtherQueriesEmpty(skipHedgeFund: true);

        var data = BuildData(hedgeFundActivity:
        [
            MakeHedgeFund(existingDate),               // duplicate
            MakeHedgeFund(new DateOnly(2025, 4, 30)),  // new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _hedgeFundRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksHedgeFundActivity>>(l => l.Count == 1),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Dividends ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_Dividends_DeduplicatesByExDate()
    {
        var existingExDate = new DateOnly(2025, 3, 10);

        _dividendQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksDividend, bool>>>(),
                It.IsAny<Expression<Func<TipRanksDividend, DateOnly>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([existingExDate]);

        SetupAllOtherQueriesEmpty(skipDividend: true);

        var data = BuildData(dividends:
        [
            MakeDividend(existingExDate),             // duplicate
            MakeDividend(new DateOnly(2025, 6, 10)),  // new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _dividendRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksDividend>>(l => l.Count == 1),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Options activity ──────────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_OptionsActivity_DeduplicatesByDate()
    {
        var existingDate = new DateOnly(2025, 4, 11);

        _optionsQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksOptionsActivity, bool>>>(),
                It.IsAny<Expression<Func<TipRanksOptionsActivity, DateOnly>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([existingDate]);

        SetupAllOtherQueriesEmpty(skipOptions: true);

        var data = BuildData(optionsActivity:
        [
            MakeOptions(existingDate),             // duplicate
            MakeOptions(new DateOnly(2025, 5, 9)), // new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _optionsRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksOptionsActivity>>(l => l.Count == 1),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Drug-pipeline entries ──────────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_DrugPipeline_DeduplicatesByNameAndStage()
    {
        _drugPipelineQuery
            .Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksDrugPipelineEntry, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TipRanksDrugPipelineEntry
            {
                StockId = StockId, Name = "DrugA", Stage = "phase2",
            }]);

        SetupAllOtherQueriesEmpty(skipDrugPipeline: true);

        var data = BuildData(drugPipeline:
        [
            MakeDrugPipeline("DrugA", "phase2"),  // duplicate — skip
            MakeDrugPipeline("DrugA", "phase3"),  // same name, new stage → new
            MakeDrugPipeline("DrugB", "phase1"),  // new name → new
        ]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _drugPipelineRepo.Verify(r => r.Insert(
            It.Is<List<TipRanksDrugPipelineEntry>>(l => l.Count == 2),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_DrugPipeline_EmptyIncoming_DoesNotQuery()
    {
        SetupAllOtherQueriesEmpty();

        await BuildSut().SyncAsync(BuildData(), StockId, CancellationToken.None);

        _drugPipelineQuery.Verify(q => q.Get(
            It.IsAny<Expression<Func<TipRanksDrugPipelineEntry, bool>>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── All-empty / all-new paths ─────────────────────────────────────────────

    [Fact]
    public async Task SyncAsync_AllEmptyData_NeverCallsAnyRepo()
    {
        await BuildSut().SyncAsync(BuildData(), StockId, CancellationToken.None);

        _analystRatingRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksAnalystRating>>(), It.IsAny<CancellationToken>()), Times.Never);
        _consensusRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksConsensusSnapshot>>(), It.IsAny<CancellationToken>()), Times.Never);
        _earningsRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksEarningsRecord>>(), It.IsAny<CancellationToken>()), Times.Never);
        _insiderRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksInsiderTransaction>>(), It.IsAny<CancellationToken>()), Times.Never);
        _hedgeFundRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksHedgeFundActivity>>(), It.IsAny<CancellationToken>()), Times.Never);
        _dividendRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksDividend>>(), It.IsAny<CancellationToken>()), Times.Never);
        _optionsRepo.Verify(r => r.Insert(It.IsAny<List<TipRanksOptionsActivity>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncAsync_AllNewData_InsertsIntoAllEightTables()
    {
        SetupAllQueriesReturningEmpty();

        var data = BuildData(
            ratingEvents: [MakeRatingEvent("r-1")],
            consensusHistory: [MakeConsensusSnapshot(new DateOnly(2025, 1, 1), false)],
            earningsCalendar: [MakeEarnings(2025, 1)],
            insiderTransactions: [MakeInsider("txn-1")],
            hedgeFundActivity: [MakeHedgeFund(new DateOnly(2025, 3, 31))],
            dividends: [MakeDividend(new DateOnly(2025, 3, 10))],
            optionsActivity: [MakeOptions(new DateOnly(2025, 4, 11))],
            drugPipeline: [MakeDrugPipeline("DrugA", "phase1")]);

        await BuildSut().SyncAsync(data, StockId, CancellationToken.None);

        _analystRatingRepo.Verify(r => r.Insert(It.Is<List<TipRanksAnalystRating>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _consensusRepo.Verify(r => r.Insert(It.Is<List<TipRanksConsensusSnapshot>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _earningsRepo.Verify(r => r.Insert(It.Is<List<TipRanksEarningsRecord>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _insiderRepo.Verify(r => r.Insert(It.Is<List<TipRanksInsiderTransaction>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _hedgeFundRepo.Verify(r => r.Insert(It.Is<List<TipRanksHedgeFundActivity>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _dividendRepo.Verify(r => r.Insert(It.Is<List<TipRanksDividend>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _optionsRepo.Verify(r => r.Insert(It.Is<List<TipRanksOptionsActivity>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        _drugPipelineRepo.Verify(r => r.Insert(It.Is<List<TipRanksDrugPipelineEntry>>(l => l.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static TipRanksData BuildData(
        IReadOnlyList<RatingEvent>? ratingEvents = null,
        IReadOnlyList<ConsensusSnapshot>? consensusHistory = null,
        IReadOnlyList<EarningsRecordData>? earningsCalendar = null,
        IReadOnlyList<InsiderTransactionRecord>? insiderTransactions = null,
        IReadOnlyList<HedgeFundActivityData>? hedgeFundActivity = null,
        IReadOnlyList<DividendData>? dividends = null,
        IReadOnlyList<OptionsActivityData>? optionsActivity = null,
        IReadOnlyList<DrugPipelineData>? drugPipeline = null) => new()
        {
            RatingEvents = ratingEvents ?? [],
            ConsensusHistory = consensusHistory ?? [],
            EarningsCalendar = earningsCalendar ?? [],
            InsiderTransactions = insiderTransactions ?? [],
            HedgeFundActivity = hedgeFundActivity ?? [],
            Dividends = dividends ?? [],
            OptionsActivity = optionsActivity ?? [],
            DrugPipeline = drugPipeline ?? [],
        };

    private static RatingEvent MakeRatingEvent(string? externalId) => new()
    {
        Symbol = "X",
        ExternalId = externalId,
        Date = DateOnly.FromDateTime(DateTime.Today),
        NewRating = "buy",
        Action = RatingAction.Reiterated,
        AnalystFirm = "Test Firm",
    };

    private static ConsensusSnapshot MakeConsensusSnapshot(DateOnly date, bool isTopAnalysts) => new()
    {
        Date = date,
        IsTopAnalysts = isTopAnalysts,
        Buy = 10,
        Hold = 3,
        Sell = 1,
    };

    private static EarningsRecordData MakeEarnings(int year, int quarter) => new()
    {
        Symbol = "X",
        FiscalYear = year,
        FiscalQuarter = quarter,
    };

    private static InsiderTransactionRecord MakeInsider(string externalId) => new()
    {
        Symbol = "X",
        ExternalId = externalId,
        TransactionDate = DateOnly.FromDateTime(DateTime.Today),
        TransactionType = "Buy",
    };

    private static HedgeFundActivityData MakeHedgeFund(DateOnly date) => new()
    {
        Symbol = "X",
        Date = date,
    };

    private static DividendData MakeDividend(DateOnly exDate) => new()
    {
        Symbol = "X",
        ExDate = exDate,
    };

    private static OptionsActivityData MakeOptions(DateOnly date) => new()
    {
        Symbol = "X",
        Date = date,
    };

    private static DrugPipelineData MakeDrugPipeline(string name, string stage) => new()
    {
        Symbol = "X",
        Name = name,
        Stage = stage,
    };

    /// <summary>
    /// Sets up all query mocks to return empty collections.
    /// Pass <c>skip*=true</c> to leave that mock unset when the test provides its own setup.
    /// </summary>
    private void SetupAllOtherQueriesEmpty(
        bool skipAnalystRating = false,
        bool skipConsensus = false,
        bool skipEarnings = false,
        bool skipInsider = false,
        bool skipHedgeFund = false,
        bool skipDividend = false,
        bool skipOptions = false,
        bool skipDrugPipeline = false)
    {
        if (!skipAnalystRating)
            _analystRatingQuery.Setup(q => q.Get(
            It.IsAny<Expression<Func<TipRanksAnalystRating, bool>>>(),
                    It.IsAny<Expression<Func<TipRanksAnalystRating, string>>>(),
                    It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipConsensus)
            _consensusQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksConsensusSnapshot, bool>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipEarnings)
            _earningsQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksEarningsRecord, bool>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipInsider)
            _insiderQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksInsiderTransaction, bool>>>(),
                It.IsAny<Expression<Func<TipRanksInsiderTransaction, string>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipHedgeFund)
            _hedgeFundQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksHedgeFundActivity, bool>>>(),
                It.IsAny<Expression<Func<TipRanksHedgeFundActivity, DateOnly>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipDividend)
            _dividendQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksDividend, bool>>>(),
                It.IsAny<Expression<Func<TipRanksDividend, DateOnly>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipOptions)
            _optionsQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksOptionsActivity, bool>>>(),
                It.IsAny<Expression<Func<TipRanksOptionsActivity, DateOnly>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);

        if (!skipDrugPipeline)
            _drugPipelineQuery.Setup(q => q.Get(
                It.IsAny<Expression<Func<TipRanksDrugPipelineEntry, bool>>>(),
                It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private void SetupAllQueriesReturningEmpty() => SetupAllOtherQueriesEmpty();
}
