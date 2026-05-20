using BullMonitor.Common.Interfaces;
using BullMonitor.Data.EF;
using BullMonitor.Backtest.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// Diagnostic: queries every event/history table to determine first date, last date,
/// row count, and distinct stock count. Used to determine the viable backtest window
/// for the inflection backtest which relies on raw event tables (not snapshots).
/// </summary>
[Collection("Backtest")]
public sealed class DataAvailabilityDiagnostic(BacktestDbFixture Fixture, ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    private readonly List<string> _lines = [];

    private void Log(string msg) { Output.WriteLine(msg); _lines.Add(msg); }

    [Fact(DisplayName = "Diagnostic: Table availability report")]
    public async Task PrintTableAvailability()
    {
        await using var db = await Fixture.Factory.Create(CancellationToken.None);

        Log("═══════════════════════════════════════════════════════════════════════════════");
        Log("  DATA AVAILABILITY REPORT — Event/History Tables for Inflection Backtest");
        Log("═══════════════════════════════════════════════════════════════════════════════");
        Log("");
        Log($"{"Table",-40} {"First Date",-12} {"Last Date",-12} {"Rows",10} {"Stocks",8} {"Interval",-12}");
        Log(new string('─', 96));

        // StockPrice — daily
        var prices = await db.StockPrices
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("StockPrice", prices?.Min, prices?.Max, prices?.Count, prices?.Stocks, "Daily");

        // TipRanksAnalystRating — event-based (each rating action)
        var analystRatings = await db.TipRanksAnalystRatings
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksAnalystRating", analystRatings?.Min, analystRatings?.Max, analystRatings?.Count, analystRatings?.Stocks, "Event");

        // TipRanksConsensusSnapshot — weekly series
        var consensus = await db.TipRanksConsensusSnapshots
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksConsensusSnapshot", consensus?.Min, consensus?.Max, consensus?.Count, consensus?.Stocks, "Weekly");

        // TipRanksEarningsRecord — per fiscal quarter
        var earnings = await db.TipRanksEarningsRecords
            .Where(e => e.Date != null)
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksEarningsRecord", earnings?.Min, earnings?.Max, earnings?.Count, earnings?.Stocks, "Quarterly");

        // TipRanksHedgeFundActivity — quarterly
        var hedgeFund = await db.TipRanksHedgeFundActivities
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksHedgeFundActivity", hedgeFund?.Min, hedgeFund?.Max, hedgeFund?.Count, hedgeFund?.Stocks, "Quarterly");

        // TipRanksInsiderTransaction — event-based
        var insiderTx = await db.TipRanksInsiderTransactions
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksInsiderTransaction", insiderTx?.Min, insiderTx?.Max, insiderTx?.Count, insiderTx?.Stocks, "Event");

        // TipRanksInsiderMonthlySummary — monthly
        var insiderMonthly = await db.TipRanksInsiderMonthlySummaries
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksInsiderMonthlySummary", insiderMonthly?.Min, insiderMonthly?.Max, insiderMonthly?.Count, insiderMonthly?.Stocks, "Monthly");

        // TipRanksOptionsActivity — daily
        var options = await db.TipRanksOptionsActivities
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksOptionsActivity", options?.Min, options?.Max, options?.Count, options?.Stocks, "Daily");

        // TipRanksMediaCoverage — event-based
        var media = await db.TipRanksMediaCoverages
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksMediaCoverage", media?.Min, media?.Max, media?.Count, media?.Stocks, "Event");

        // TipRanksBloggerPost — event-based
        var bloggers = await db.TipRanksBloggerPosts
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksBloggerPost", bloggers?.Min, bloggers?.Max, bloggers?.Count, bloggers?.Stocks, "Event");

        // FinraShortVolumeDaily — daily
        var finraDaily = await db.FinraShortVolumeDaily
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("FinraShortVolumeDaily", finraDaily?.Min, finraDaily?.Max, finraDaily?.Count, finraDaily?.Stocks, "Daily");

        // FinraShortInterest — bi-weekly
        var finraSi = await db.FinraShortInterests
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("FinraShortInterest", finraSi?.Min, finraSi?.Max, finraSi?.Count, finraSi?.Stocks, "Bi-weekly");

        // FinvizSnapshot — daily
        var finviz = await db.FinvizSnapshots
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("FinvizSnapshot", finviz?.Min, finviz?.Max, finviz?.Count, finviz?.Stocks, "Daily");

        // EdgarFundamental — quarterly filings (PeriodEnd = fiscal period end date)
        var edgar = await db.EdgarFundamentals
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.PeriodEnd), Max = g.Max(p => p.PeriodEnd), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("EdgarFundamental", edgar?.Min, edgar?.Max, edgar?.Count, edgar?.Stocks, "Quarterly");

        // TipRanksQuarterlyRatio — quarterly fundamentals
        var qr = await db.TipRanksQuarterlyRatios
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksQuarterlyRatio", qr?.Min, qr?.Max, qr?.Count, qr?.Stocks, "Quarterly");

        // TipRanksDividend
        var divs = await db.TipRanksDividends
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksDividend", divs?.Min, divs?.Max, divs?.Count, divs?.Stocks, "Event");

        // TipRanksBuyback
        var buybacks = await db.TipRanksBuybacks
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date), Count = g.Count(), Stocks = g.Select(p => p.StockId).Distinct().Count() })
            .FirstOrDefaultAsync();
        PrintRow("TipRanksBuyback", buybacks?.Min, buybacks?.Max, buybacks?.Count, buybacks?.Stocks, "Quarterly");

        // Provider availability summary
        Log("");
        Log("── Provider Availability (IsKnown = false → unavailable) ──");
        var availability = await db.StockProviderAvailabilities
            .GroupBy(a => a.ProviderName)
            .Select(g => new { Provider = g.Key, Known = g.Count(a => a.IsKnown), Unknown = g.Count(a => !a.IsKnown) })
            .ToListAsync();
        foreach (var a in availability.OrderBy(x => x.Provider.ToString()))
            Log($"  {a.Provider,-20} Known={a.Known,5}  Unknown={a.Unknown,5}  Available={a.Known - a.Unknown}");

        Log("");
        Log("═══════════════════════════════════════════════════════════════════════════════");

        // Write report to file for easy access
        var outputDir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "BacktestResults");
        Directory.CreateDirectory(outputDir);
        var outputPath = Path.Combine(outputDir, "DataAvailabilityReport.txt");
        await File.WriteAllLinesAsync(outputPath, _lines);
        Output.WriteLine($"\nReport written to: {outputPath}");
    }

    private void PrintRow(string table, DateOnly? min, DateOnly? max, int? count, int? stocks, string interval)
    {
        Log($"  {table,-38} {min?.ToString("yyyy-MM-dd") ?? "N/A",-12} {max?.ToString("yyyy-MM-dd") ?? "N/A",-12} {count?.ToString("N0") ?? "0",10} {stocks?.ToString() ?? "0",8} {interval,-12}");
    }
}
