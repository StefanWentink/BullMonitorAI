using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.EF.Extensions;
using BullMonitor.ML.Extensions;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Data.Analysis.Tests.Integration;

/// <summary>
/// Integration test that exercises the full backfill pipeline for a single stock over a month.
/// Uses the real DB (read-only) but captures the score output instead of writing to the repository.
/// Asserts that FundamentalScore and FoundationScore are stable (no unexplained dips between weeks).
/// </summary>
[Collection("Integration")]
public class ScoreHistoryStabilityTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private readonly ITestOutputHelper _output;

    public ScoreHistoryStabilityTests(ITestOutputHelper output)
    {
        _output = output;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var services = new ServiceCollection();

        services.AddLogging(builder => builder
            .SetMinimumLevel(LogLevel.Debug)
            .AddConsole());

        services
            .AddBullMonitorDbContext(configuration)
            .AddStockAnalysis(configuration)
            .AddMlScoring(configuration);

        // Use in-memory distributed cache so we never hit stale Redis entries.
        services.AddDistributedMemoryCache();

        // Mock the score history repository — we don't need persisted velocity data for this test.
        services.AddSingleton<IStockScoreHistoryRepository, NullScoreHistoryRepository>();

        // Mock the stock price service — GetRankedStocks doesn't call it, but it's a constructor dependency.
        services.AddSingleton<IStockPriceService, NullStockPriceService>();

        _serviceProvider = services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("DAVE")]
    //[InlineData("MSFT")]
    //[InlineData("MU")]
    public async Task BackfillMonth_ScoresAreStableAcrossWeeks(string symbol)
    {
        var analysisService = _serviceProvider.GetRequiredService<IStockAnalysisService>();
        var cache = _serviceProvider.GetRequiredService<IDistributedCache>();
        var options = _serviceProvider.GetRequiredService<IOptions<StockAnalysisOptions>>();

        var end = new DateOnly(2026, 04, 20);
        var start = end.AddDays(-7);
        var current = start;

        var weeklySnapshots = new List<(DateOnly Date, StockScoreHistory Snapshot)>();

        while (current <= end)
        {
            // Evict cache for fresh computation each week — same as SnapshotDateAsync does.
            var cacheKey = $"ranked-stocks:{current:yyyy-MM-dd}";
            await cache.RemoveAsync(cacheKey);

            var ranked = await analysisService.GetRankedStocks(current, CancellationToken.None);
            var stockResult = ranked
                .FirstOrDefault(r => string.Equals(r.Symbol, symbol, StringComparison.OrdinalIgnoreCase));

            if (stockResult is null)
            {
                _output.WriteLine($"[{current:yyyy-MM-dd}] {symbol}: NOT FOUND in ranked results");
                current = current.AddDays(7);
                continue;
            }

            var snapshot = new StockScoreHistory
            {
                StockId = stockResult.StockId,
                SnapshotDate = current,
                OverallScore = stockResult.Scores.OverallScore,
                MomentumScore = stockResult.Scores.MomentumScore,
                FundamentalScore = stockResult.Scores.FundamentalScore,
                GrowthScore = stockResult.Scores.GrowthScore,
                FoundationScore = stockResult.Scores.FoundationScore,
                OpportunityScore = stockResult.Scores.OpportunityScore,
            };

            weeklySnapshots.Add((current, snapshot));

            _output.WriteLine(
                $"[{current:yyyy-MM-dd}] {symbol}: Overall={snapshot.OverallScore:F1} " +
                $"Momentum={snapshot.MomentumScore:F1} Fundamental={snapshot.FundamentalScore:F1} " +
                $"Growth={snapshot.GrowthScore:F1} Foundation={snapshot.FoundationScore:F1} " +
                $"Opportunity={snapshot.OpportunityScore:F1}");

            current = current.AddDays(7);
        }

        weeklySnapshots.Should().HaveCountGreaterThanOrEqualTo(3,
            "need at least 3 weeks to detect stability issues");

        // ── Stability assertion ───────────────────────────────────────────────────
        // FundamentalScore should NOT vary by more than 15% between consecutive weeks
        // for the same stock — EDGAR/Finviz structural data doesn't change that fast.
        // A larger swing indicates a data-loading bug (stale cache, missing provider data, etc.)
        var fundamentalScores = weeklySnapshots
            .Where(w => w.Snapshot.FundamentalScore.HasValue)
            .Select(w => (w.Date, Score: w.Snapshot.FundamentalScore!.Value))
            .ToList();

        for (var i = 1; i < fundamentalScores.Count; i++)
        {
            var prev = fundamentalScores[i - 1];
            var curr = fundamentalScores[i];
            var delta = Math.Abs(curr.Score - prev.Score);
            var maxAllowedDelta = Math.Max(prev.Score, curr.Score) * 0.15;

            delta.Should().BeLessThanOrEqualTo(maxAllowedDelta,
                $"FundamentalScore for {symbol} swung {delta:F1} pts between " +
                $"{prev.Date:yyyy-MM-dd} ({prev.Score:F1}) and {curr.Date:yyyy-MM-dd} ({curr.Score:F1}) — " +
                $"max allowed delta is {maxAllowedDelta:F1} (15% of peak). " +
                $"This likely indicates stale cache or data-loading issues.");
        }

        // Same check for FoundationScore
        var foundationScores = weeklySnapshots
            .Where(w => w.Snapshot.FoundationScore.HasValue)
            .Select(w => (w.Date, Score: w.Snapshot.FoundationScore!.Value))
            .ToList();

        for (var i = 1; i < foundationScores.Count; i++)
        {
            var prev = foundationScores[i - 1];
            var curr = foundationScores[i];
            var delta = Math.Abs(curr.Score - prev.Score);
            var maxAllowedDelta = Math.Max(prev.Score, curr.Score) * 0.15;

            delta.Should().BeLessThanOrEqualTo(maxAllowedDelta,
                $"FoundationScore for {symbol} swung {delta:F1} pts between " +
                $"{prev.Date:yyyy-MM-dd} ({prev.Score:F1}) and {curr.Date:yyyy-MM-dd} ({curr.Score:F1}) — " +
                $"max allowed delta is {maxAllowedDelta:F1} (15% of peak). " +
                $"This likely indicates stale cache or data-loading issues.");
        }
    }

    public void Dispose() => _serviceProvider.Dispose();

    /// <summary>
    /// No-op repository that captures nothing. The test only needs to verify computed scores,
    /// not persistence. Returns empty results for all read operations.
    /// </summary>
    private sealed class NullScoreHistoryRepository : IStockScoreHistoryRepository
    {
        public Task<int> InsertNewAsync(IReadOnlyList<StockScoreHistory> snapshots, CancellationToken cancellationToken) => Task.FromResult(0);
        public Task UpsertAsync(IReadOnlyList<StockScoreHistory> snapshots, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<Dictionary<int, StockScoreHistory>> GetLatestPerStockAsync(CancellationToken cancellationToken) => Task.FromResult(new Dictionary<int, StockScoreHistory>());
        public Task<Dictionary<int, StockScoreHistory>> GetClosestPastPerStockAsync(DateOnly targetDate, int searchWindowDays, CancellationToken cancellationToken) => Task.FromResult(new Dictionary<int, StockScoreHistory>());
        public Task<IReadOnlyList<StockScoreHistory>> GetRecentWindowAllAsync(int days, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<StockScoreHistory>>([]);
        public Task<List<StockScoreHistory>> GetForStockAsync(int stockId, int days, CancellationToken cancellationToken) => Task.FromResult(new List<StockScoreHistory>());
        public Task<Dictionary<int, List<StockScoreHistory>>> GetWindowForVelocityAsync(DateOnly targetDate, int lookbackDays, CancellationToken cancellationToken) => Task.FromResult(new Dictionary<int, List<StockScoreHistory>>());
    }

    private sealed class NullStockPriceService : IStockPriceService
    {
        public Task<StockPrice?> GetLatestForStock(int stockId, CancellationToken cancellationToken) => Task.FromResult<StockPrice?>(null);
        public Task<StockPrice?> GetForStockOnDate(int stockId, DateOnly date, CancellationToken cancellationToken) => Task.FromResult<StockPrice?>(null);
        public Task<List<StockPrice>> GetRecentForStock(int stockId, int maxCount, CancellationToken cancellationToken) => Task.FromResult(new List<StockPrice>());
        public Task<List<StockPrice>> GetRecentBySymbol(string symbol, int maxCount, CancellationToken cancellationToken) => Task.FromResult(new List<StockPrice>());
    }
}
