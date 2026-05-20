using System.Globalization;
using BullMonitor.Backtest.Infrastructure;
using Xunit;
using Xunit.Abstractions;
using static BullMonitor.Backtest.Infrastructure.BreakoutDetectionService;
using static BullMonitor.Backtest.Infrastructure.BreakoutFingerprintEngine;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Breakout reverse-engineering: finds actual breakout events in price history,
/// then looks backwards to identify what signals were present 1-2 weeks before.
/// <para>
/// This answers: "What do stocks look like BEFORE they break out?" rather than
/// "What happens on average to stocks with high signal X?"
/// </para>
/// <para>
/// Performance: loads price data once and snapshot data once, then runs all threshold
/// variants in-memory (avoids redundant multi-million-row DB queries per variant).
/// </para>
/// </summary>
[Collection("Backtest")]
public sealed class BreakoutFingerprintScenarios(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    // StockScoreHistory starts Dec 30 2024 — we need 1-2 weeks before the breakout
    private static readonly DateOnly ScoreHistoryStart = new(2025, 1, 13);
    private static readonly DateOnly EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    // ── Daily breakout variants (single DB load, all thresholds in one pass) ─

    [Fact(DisplayName = "Breakout Fingerprint: Daily (all thresholds)")]
    public async Task DailyBreakouts()
    {
        var detection = new BreakoutDetectionService(Fixture.Factory);
        var engine = new BreakoutFingerprintEngine(Fixture.Factory);

        Output.WriteLine("Loading price data (once for all daily thresholds)...");
        var cache = await detection.LoadAndCachePriceData(ScoreHistoryStart, EndDate, CancellationToken.None);
        Output.WriteLine($"  Loaded {cache.ByStock.Count} stocks, {cache.ByStock.Values.Sum(p => p.Length)} price points.");

        double[] thresholds = [0.10, 0.15, 0.20, 0.25];

        // Pre-load snapshots once (covers all events from lowest threshold)
        var allEvents = FindDailyBreakouts(0.10, cache.ByStock, cache.SpyDailyReturns, cache.SymbolMap);
        Output.WriteLine($"  Lowest threshold (10%) raw events: {allEvents.Count}");
        allEvents = FilterLotteryStocks(allEvents, cache.ByStock, msg => Output.WriteLine(msg));

        if (allEvents.Count > 0)
            await engine.LoadAndCacheSnapshots(
                allEvents.Min(e => e.EventDate), allEvents.Max(e => e.EventDate),
                maxWeeksBeforeEvent: 2, msg => Output.WriteLine(msg), CancellationToken.None);

        foreach (var threshold in thresholds)
        {
            Output.WriteLine($"\n\n{'═',60}");
            Output.WriteLine($"═══ Daily Breakout: ≥{threshold * 100:0}% (price-scaled, min $5 move) ═══");
            Output.WriteLine($"  Date range: {ScoreHistoryStart:yyyy-MM-dd} → {EndDate:yyyy-MM-dd}");

            var events = FindDailyBreakouts(threshold, cache.ByStock, cache.SpyDailyReturns, cache.SymbolMap);
            Output.WriteLine($"  Raw events: {events.Count}");
            events = FilterLotteryStocks(events, cache.ByStock, msg => Output.WriteLine(msg));

            if (events.Count == 0) { Output.WriteLine("  No events found — skipping."); continue; }

            PrintEventSummary(events);
            await AnalyzeAndReport(engine, events, $"Daily_{threshold * 100:0}pct");
        }
    }

    // ── Weekly breakout variants ─────────────────────────────────────────────

    [Fact(DisplayName = "Breakout Fingerprint: Weekly (all thresholds)")]
    public async Task WeeklyBreakouts()
    {
        var detection = new BreakoutDetectionService(Fixture.Factory);
        var engine = new BreakoutFingerprintEngine(Fixture.Factory);

        Output.WriteLine("Loading price data (once for all weekly thresholds)...");
        var cache = await detection.LoadAndCachePriceData(ScoreHistoryStart, EndDate, CancellationToken.None);
        Output.WriteLine($"  Loaded {cache.ByStock.Count} stocks, {cache.ByStock.Values.Sum(p => p.Length)} price points.");

        double[] thresholds = [0.20, 0.25, 0.30];

        var allEvents = FindWeeklyBreakouts(0.20, cache.ByStock, cache.SpyDailyReturns, cache.SymbolMap);
        Output.WriteLine($"  Lowest threshold (20%) raw events: {allEvents.Count}");
        allEvents = FilterLotteryStocks(allEvents, cache.ByStock, msg => Output.WriteLine(msg));

        if (allEvents.Count > 0)
            await engine.LoadAndCacheSnapshots(
                allEvents.Min(e => e.EventDate), allEvents.Max(e => e.EventDate),
                maxWeeksBeforeEvent: 2, msg => Output.WriteLine(msg), CancellationToken.None);

        foreach (var threshold in thresholds)
        {
            Output.WriteLine($"\n\n{'═',60}");
            Output.WriteLine($"═══ Weekly Breakout: ≥{threshold * 100:0}% in one week ═══");
            Output.WriteLine($"  Date range: {ScoreHistoryStart:yyyy-MM-dd} → {EndDate:yyyy-MM-dd}");

            var events = FindWeeklyBreakouts(threshold, cache.ByStock, cache.SpyDailyReturns, cache.SymbolMap);
            Output.WriteLine($"  Raw events: {events.Count}");
            events = FilterLotteryStocks(events, cache.ByStock, msg => Output.WriteLine(msg));

            if (events.Count == 0) { Output.WriteLine("  No events found — skipping."); continue; }

            PrintEventSummary(events);
            await AnalyzeAndReport(engine, events, $"Weekly_{threshold * 100:0}pct");
        }
    }

    // ── Win streak variants ──────────────────────────────────────────────────

    [Fact(DisplayName = "Breakout Fingerprint: Win Streak (all lengths)")]
    public async Task WinStreakBreakouts()
    {
        var detection = new BreakoutDetectionService(Fixture.Factory);
        var engine = new BreakoutFingerprintEngine(Fixture.Factory);

        Output.WriteLine("Loading price data (once for all streak lengths)...");
        var cache = await detection.LoadAndCachePriceData(ScoreHistoryStart, EndDate, CancellationToken.None);
        Output.WriteLine($"  Loaded {cache.ByStock.Count} stocks, {cache.ByStock.Values.Sum(p => p.Length)} price points.");

        int[] minDays = [8, 12];

        var allEvents = FindWinStreaks(8, cache.ByStock, cache.SymbolMap);
        Output.WriteLine($"  Lowest threshold (8-day) raw events: {allEvents.Count}");
        allEvents = FilterLotteryStocks(allEvents, cache.ByStock, msg => Output.WriteLine(msg));

        if (allEvents.Count > 0)
            await engine.LoadAndCacheSnapshots(
                allEvents.Min(e => e.EventDate), allEvents.Max(e => e.EventDate),
                maxWeeksBeforeEvent: 2, msg => Output.WriteLine(msg), CancellationToken.None);

        foreach (var min in minDays)
        {
            Output.WriteLine($"\n\n{'═',60}");
            Output.WriteLine($"═══ Win Streak Breakout: ≥{min} consecutive up days ═══");
            Output.WriteLine($"  Date range: {ScoreHistoryStart:yyyy-MM-dd} → {EndDate:yyyy-MM-dd}");

            var events = FindWinStreaks(min, cache.ByStock, cache.SymbolMap);
            Output.WriteLine($"  Raw events: {events.Count}");
            events = FilterLotteryStocks(events, cache.ByStock, msg => Output.WriteLine(msg));

            if (events.Count == 0) { Output.WriteLine("  No events found — skipping."); continue; }

            PrintEventSummary(events);
            await AnalyzeAndReport(engine, events, $"Streak_{min}day");
        }
    }

    // ── Shared analysis logic ────────────────────────────────────────────────

    private async Task AnalyzeAndReport(
        BreakoutFingerprintEngine engine,
        List<BreakoutEvent> events,
        string label)
    {
        Output.WriteLine($"╔══════════════════════════════════════════════════════════════╗");
        Output.WriteLine($"║  BREAKOUT EVENT SUMMARY: {label,-36} ║");
        Output.WriteLine($"╠══════════════════════════════════════════════════════════════╣");
        Output.WriteLine($"║  Events measured:     {events.Count,6}                                ║");
        Output.WriteLine($"║  Unique stocks:       {events.Select(e => e.StockId).Distinct().Count(),6}                                ║");
        Output.WriteLine($"║  Avg magnitude:       {events.Average(e => e.Magnitude) * 100,5:+0.0}%                               ║");
        Output.WriteLine($"║  Median magnitude:    {events.OrderBy(e => e.Magnitude).ElementAt(events.Count / 2).Magnitude * 100,5:+0.0}%                               ║");
        Output.WriteLine($"║  Date range:          {events.Min(e => e.EventDate):yyyy-MM-dd} → {events.Max(e => e.EventDate):yyyy-MM-dd}       ║");
        Output.WriteLine($"╚══════════════════════════════════════════════════════════════╝");
        Output.WriteLine("");

        // Build fingerprints at 1-week and 2-week lookback
        var fp1w = await engine.BuildFingerprints(events, weeksBeforeEvent: 1, msg => Output.WriteLine(msg), CancellationToken.None);
        var fp2w = await engine.BuildFingerprints(events, weeksBeforeEvent: 2, msg => Output.WriteLine(msg), CancellationToken.None);

        Output.WriteLine("");
        Output.WriteLine("─── Affinity Analysis: 1 week before breakout ───");
        var affinity1w = engine.ComputeAffinities(fp1w, msg => Output.WriteLine(msg));
        PrintAffinities(affinity1w, "1w");

        Output.WriteLine("");
        Output.WriteLine("─── Affinity Analysis: 2 weeks before breakout ───");
        var affinity2w = engine.ComputeAffinities(fp2w, msg => Output.WriteLine(msg));
        PrintAffinities(affinity2w, "2w");

        // Write CSV
        var outputDir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "BacktestResults", "Breakout");
        Directory.CreateDirectory(outputDir);
        WriteCsv(affinity1w, affinity2w, Path.Combine(outputDir, $"Breakout_{label}_Affinities.csv"));
        WriteEventsCsv(events, Path.Combine(outputDir, $"Breakout_{label}_Events.csv"));

        Output.WriteLine($"\n  Results written to: {outputDir}");
    }

    private void PrintEventSummary(List<BreakoutEvent> events)
    {
        Output.WriteLine($"  Unique stocks: {events.Select(e => e.StockId).Distinct().Count()}");
        Output.WriteLine($"  Avg magnitude: {events.Average(e => e.Magnitude) * 100:+0.0}%");
        Output.WriteLine($"  Median magnitude: {events.OrderBy(e => e.Magnitude).ElementAt(events.Count / 2).Magnitude * 100:+0.0}%");
        Output.WriteLine($"  Top 5 events:");
        foreach (var e in events.OrderByDescending(e => e.Magnitude).Take(5))
            Output.WriteLine($"    {e.Symbol,-8} {e.EventDate:yyyy-MM-dd} {e.Magnitude * 100:+0.0}% (SPY: {(e.SpyReturnSameDay ?? 0) * 100:+0.0}%)");
        Output.WriteLine("");
    }

    private void PrintAffinities(List<LeafBreakoutAffinity> affinities, string lookback)
    {
        Output.WriteLine($"\n  {"Leaf",-35} {"Pillar",-16} {"N",4} {"Avail%",6} {"Median",6} {"Mean",6} {"P25",5} {"P75",5} {">50%",5} {"LvlLift",7} {"MedΔ",6} {"Δ>0%",5} {"ΔLift",5}");
        Output.WriteLine($"  {new string('─', 130)}");

        // Top by level lift
        Output.WriteLine($"  ── Top 20 by LEVEL LIFT (high absolute score over-represented before breakouts) ──");
        foreach (var a in affinities.Where(a => a.EventCount >= 5).OrderByDescending(a => a.LevelLift).Take(20))
            PrintAffinityRow(a);

        Output.WriteLine("");
        Output.WriteLine($"  ── Top 20 by DELTA LIFT (improving signal over-represented before breakouts) ──");
        foreach (var a in affinities.Where(a => a.EventCount >= 5 && a.DeltaLift > 0).OrderByDescending(a => a.DeltaLift).Take(20))
            PrintAffinityRow(a);

        Output.WriteLine("");
        Output.WriteLine($"  ── Top 20 by MEDIAN SCORE (highest absolute median before breakouts) ──");
        foreach (var a in affinities.Where(a => a.EventCount >= 5 && a.MedianScore.HasValue).OrderByDescending(a => a.MedianScore).Take(20))
            PrintAffinityRow(a);

        Output.WriteLine("");
        Output.WriteLine($"  ── Top 20 by ABOVE-MEDIAN RATE (most consistently >50 before breakouts) ──");
        foreach (var a in affinities.Where(a => a.EventCount >= 5).OrderByDescending(a => a.AboveMedianRate).Take(20))
            PrintAffinityRow(a);
    }

    private void PrintAffinityRow(LeafBreakoutAffinity a)
    {
        Output.WriteLine($"  {a.LeafName,-35} {a.PillarName,-16} {a.EventCount,4} {a.AvailabilityRate * 100,5:0}% {a.MedianScore,6:0.0} {a.MeanScore,6:0.0} {a.P25Score,5:0.0} {a.P75Score,5:0.0} {a.AboveMedianRate * 100,4:0}% {a.LevelLift,7:0.00}x {(a.MedianDelta.HasValue ? a.MedianDelta.Value.ToString("0.0") : "n/a"),6} {(a.PositiveDeltaRate.HasValue ? (a.PositiveDeltaRate.Value * 100).ToString("0") + "%" : "n/a"),5} {(a.DeltaLift > 0 ? a.DeltaLift.ToString("0.00") + "x" : "n/a"),5}");
    }

    private static void WriteCsv(
        List<LeafBreakoutAffinity> affinity1w,
        List<LeafBreakoutAffinity> affinity2w,
        string path)
    {
        var inv = CultureInfo.InvariantCulture;
        var lines = new List<string>
        {
            "LeafName,PillarName,Lookback,EventCount,TotalEvents,AvailabilityRate,MedianScore,MeanScore,P25Score,P75Score,AboveMedianRate,LevelRate,LevelLift,MedianDelta,MeanDelta,PositiveDeltaRate,DeltaRate,DeltaLift"
        };

        void AddRows(List<LeafBreakoutAffinity> affinities, string lookback)
        {
            foreach (var a in affinities.OrderByDescending(a => a.LevelLift))
                lines.Add(string.Join(",",
                    a.LeafName, a.PillarName, lookback,
                    a.EventCount, a.TotalEvents,
                    a.AvailabilityRate.ToString("F3", inv),
                    (a.MedianScore ?? 0).ToString("F1", inv),
                    (a.MeanScore ?? 0).ToString("F1", inv),
                    (a.P25Score ?? 0).ToString("F1", inv),
                    (a.P75Score ?? 0).ToString("F1", inv),
                    a.AboveMedianRate.ToString("F3", inv),
                    a.TopQuintileRate.ToString("F3", inv),
                    a.LevelLift.ToString("F3", inv),
                    a.MedianDelta?.ToString("F2", inv) ?? "",
                    a.MeanDelta?.ToString("F2", inv) ?? "",
                    a.PositiveDeltaRate?.ToString("F3", inv) ?? "",
                    a.TopQuintileDeltaRate.ToString("F3", inv),
                    a.DeltaLift.ToString("F3", inv)));
        }

        AddRows(affinity1w, "1w");
        AddRows(affinity2w, "2w");
        File.WriteAllLines(path, lines);
    }

    private static void WriteEventsCsv(List<BreakoutEvent> events, string path)
    {
        var inv = CultureInfo.InvariantCulture;
        var lines = new List<string> { "Symbol,StockId,EventDate,Type,Magnitude,SpyReturn" };

        foreach (var e in events.OrderByDescending(e => e.Magnitude))
            lines.Add($"{e.Symbol},{e.StockId},{e.EventDate:yyyy-MM-dd},{e.Type},{e.Magnitude.ToString("F4", inv)},{(e.SpyReturnSameDay ?? 0).ToString("F4", inv)}");

        File.WriteAllLines(path, lines);
    }
}
