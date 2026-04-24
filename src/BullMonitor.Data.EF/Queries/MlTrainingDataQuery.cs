using BullMonitor.Common.Interfaces;
using BullMonitor.ML.Data;
using BullMonitor.ML.Queries;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Loads TipRanks + StockPrice data per stock and assembles <see cref="MlRawTrainingRow"/>s.
/// TipRanksRating and ZacksRating are excluded (insufficient history).
/// Drug-pipeline stocks are flagged via <see cref="MlRawTrainingRow.HasDrugPipeline"/>
/// for the trainer to exclude from the general model.
/// </summary>
internal sealed class MlTrainingDataQuery(IFactory<BullMonitorDbContext> DbContextFactory)
    : IMlTrainingDataQuery
{
    private const int AnalystEventWindow = 60;
    private const int InsiderEventWindow = 90;
    private const int OptionsWindow = 20;
    private const int PriceWindow = 30;
    private const int ForwardLabel7D = 7;
    private const int ForwardLabel14D = 14;
    private const int ForwardLabel28D = 28;
    private const int ConsensusDeltaOffset = 14;

    public async Task<List<MlRawTrainingRow>> GetTrainingRowsAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var stockIds = await db.Stocks.AsNoTracking()
            .Where(s => s.IsActive).Select(s => new { s.Id, s.Symbol })
            .ToListAsync(cancellationToken);

        // One snapshot per ISO week per stock — avoids 1M+ rows of repeated identical features.
        // We snap to Monday so cross-sectional labels are computed on a consistent cadence.
        var weeklyMondays = Enumerable
            .Range(0, (to.DayNumber - from.DayNumber) + 1)
            .Select(i => from.AddDays(i))
            .Where(d => d.DayOfWeek == DayOfWeek.Monday)
            .ToList();

        var dataFrom = from.AddDays(-(Math.Max(AnalystEventWindow, InsiderEventWindow) + 5));
        var dataTo = to.AddDays(ForwardLabel28D + 5);
        var rows = new List<MlRawTrainingRow>(stockIds.Count * weeklyMondays.Count);

        foreach (var stock in stockIds)
        {
            var data = await LoadAsync(db, stock.Id, dataFrom, dataTo, cancellationToken);
            foreach (var date in weeklyMondays)
            {
                var row = Build(stock.Id, stock.Symbol, date, data, rsRating: null, forward: true);
                if (row is not null) rows.Add(row);
            }
        }
        return rows;
    }

    public async Task<List<MlRawTrainingRow>> GetInferenceRowsAsync(
        DateOnly referenceDate, CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var stockIds = await db.Stocks.AsNoTracking()
            .Where(s => s.IsActive).Select(s => new { s.Id, s.Symbol })
            .ToListAsync(cancellationToken);

        var dataFrom = referenceDate.AddDays(-(Math.Max(AnalystEventWindow, InsiderEventWindow) + 5));
        var rows = new List<MlRawTrainingRow>(stockIds.Count);

        foreach (var stock in stockIds)
        {
            var data = await LoadAsync(db, stock.Id, dataFrom, referenceDate, cancellationToken);
            if (data.Prices.Count == 0 && data.AnalystEvents.Count == 0) continue;
            var row = Build(stock.Id, stock.Symbol, referenceDate, data, rsRating: null, forward: false);
            if (row is not null) rows.Add(row);
        }
        return rows;
    }

    // ── Private data bag ─────────────────────────────────────────────────────

    private sealed record StockData(
        List<BullMonitor.Data.Abstractions.Entities.TipRanksAnalystRating> AnalystEvents,
        List<BullMonitor.Data.Abstractions.Entities.TipRanksConsensusSnapshot> Consensus,
        List<BullMonitor.Data.Abstractions.Entities.TipRanksInsiderTransaction> InsiderTx,
        List<BullMonitor.Data.Abstractions.Entities.TipRanksOptionsActivity> Options,
        List<BullMonitor.Data.Abstractions.Entities.TipRanksHedgeFundActivity> HedgeFund,
        List<BullMonitor.Data.Abstractions.Entities.TipRanksEarningsRecord> Earnings,
        List<BullMonitor.Data.Abstractions.Entities.TipRanksDividend> Dividends,
        List<BullMonitor.Data.Abstractions.Entities.StockPrice> Prices,
        List<BullMonitor.Data.Abstractions.Entities.FinraShortInterest> ShortInterests,
        bool HasDrugPipeline);

    private static async Task<StockData> LoadAsync(
        BullMonitorDbContext db, int stockId,
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        var analysts = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksAnalystRating>().AsNoTracking()
            .Where(r => r.StockId == stockId && r.RatingDate >= from && r.RatingDate <= to)
            .ToListAsync(ct);

        var consensus = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksConsensusSnapshot>().AsNoTracking()
            .Where(c => c.StockId == stockId && c.Date >= from && c.Date <= to)
            .OrderBy(c => c.Date).ToListAsync(ct);

        var insiders = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksInsiderTransaction>().AsNoTracking()
            .Where(t => t.StockId == stockId && t.TransactionDate >= from && t.TransactionDate <= to)
            .ToListAsync(ct);

        var options = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksOptionsActivity>().AsNoTracking()
            .Where(o => o.StockId == stockId && o.Date >= from && o.Date <= to)
            .OrderBy(o => o.Date).ToListAsync(ct);

        var hf = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksHedgeFundActivity>().AsNoTracking()
            .Where(h => h.StockId == stockId && h.Date <= to)
            .OrderBy(h => h.Date).ToListAsync(ct);

        var earnings = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksEarningsRecord>().AsNoTracking()
            .Where(e => e.StockId == stockId)
            .OrderByDescending(e => e.ReportedDate).ToListAsync(ct);

        var dividends = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksDividend>().AsNoTracking()
            .Where(d => d.StockId == stockId)
            .OrderBy(d => d.ExDate).ToListAsync(ct);

        var prices = await db.Set<BullMonitor.Data.Abstractions.Entities.StockPrice>().AsNoTracking()
            .Where(p => p.StockId == stockId && p.Date >= from && p.Date <= to)
            .OrderBy(p => p.Date).ToListAsync(ct);

        var hasDrug = await db.Set<BullMonitor.Data.Abstractions.Entities.TipRanksDrugPipelineEntry>().AsNoTracking()
            .AnyAsync(p => p.StockId == stockId
                && p.Status != "terminated" && p.Status != "discontinued"
                && p.Stage != "discontinued", ct);

        var shortInterests = await db.Set<BullMonitor.Data.Abstractions.Entities.FinraShortInterest>().AsNoTracking()
            .Where(si => si.StockId == stockId && si.SettlementDate <= to)
            .OrderByDescending(si => si.SettlementDate)
            .Take(12) // ~6 months of bi-weekly settlements
            .ToListAsync(ct);

        return new StockData(analysts, consensus, insiders, options, hf, earnings, dividends, prices, shortInterests, hasDrug);
    }

    // ── Per-date row assembly ─────────────────────────────────────────────────

    private static MlRawTrainingRow? Build(
        int stockId, string symbol, DateOnly date,
        StockData d, double? rsRating, bool forward)
    {
        var pricesBefore = d.Prices
            .Where(p => p.Date <= date && p.Date >= date.AddDays(-(PriceWindow + 5)))
            .OrderBy(p => p.Date).ToList();

        var priceAt0 = pricesBefore.LastOrDefault()?.Close;
        if (priceAt0 is null) return null;


        decimal? price7 = forward
            ? d.Prices.Where(p => p.Date >= date.AddDays(ForwardLabel7D) && p.Date <= date.AddDays(ForwardLabel7D + 5))
                      .OrderBy(p => p.Date).FirstOrDefault()?.Close : null;
        decimal? price14 = forward
            ? d.Prices.Where(p => p.Date >= date.AddDays(ForwardLabel14D) && p.Date <= date.AddDays(ForwardLabel14D + 5))
                      .OrderBy(p => p.Date).FirstOrDefault()?.Close : null;
        decimal? price28 = forward
            ? d.Prices.Where(p => p.Date >= date.AddDays(ForwardLabel28D) && p.Date <= date.AddDays(ForwardLabel28D + 5))
                      .OrderBy(p => p.Date).FirstOrDefault()?.Close : null;

        var cNow = d.Consensus.LastOrDefault(c => !c.IsTopAnalysts && c.Date <= date);
        var cPrior = d.Consensus.LastOrDefault(c => !c.IsTopAnalysts && c.Date <= date.AddDays(-ConsensusDeltaOffset));
        var cTop = d.Consensus.LastOrDefault(c => c.IsTopAnalysts && c.Date <= date);

        var optsBefore = d.Options.Where(o => o.Date <= date).OrderByDescending(o => o.Date).ToList();
        var optsNow = optsBefore.FirstOrDefault();
        var optsMinus5 = d.Options.LastOrDefault(o => o.Date <= date.AddDays(-5));

        var hfBefore = d.HedgeFund.Where(h => h.Date <= date).OrderByDescending(h => h.Date).ToList();

        var earnBefore = d.Earnings.Where(e => e.ReportedDate.HasValue && e.ReportedDate <= date).ToList();
        var lastEarning = earnBefore.FirstOrDefault();
        var epsBeat = BeatStreak(earnBefore, e => e.EpsSurprisePercent > 0);
        var revBeat = BeatStreak(earnBefore, e => e.RevenueSurprisePercent > 0);

        var nextDiv = d.Dividends.Where(dv => dv.ExDate > date && dv.ExDate <= date.AddDays(60)).MinBy(dv => dv.ExDate);
        var lastDiv = d.Dividends.LastOrDefault(dv => dv.ExDate <= date);

        return new MlRawTrainingRow
        {
            StockId = stockId,
            Symbol = symbol,
            SnapshotDate = date,
            PriceAtSnapshot = priceAt0,
            PriceAt7Days = price7,
            PriceAt14Days = price14,
            PriceAt28Days = price28,
            AnalystEvents = d.AnalystEvents
                .Where(e => e.RatingDate > date.AddDays(-AnalystEventWindow) && e.RatingDate <= date)
                .Select(e => new AnalystEvent(e.RatingDate, e.NewRating, e.Action,
                                              e.PriceTarget, e.PreviousPriceTarget, e.AnalystRank, e.AnalystSuccessRate))
                .ToList(),
            ConsensusNow = cNow is null ? null : new ConsensusWindow(cNow.BuyCount, cNow.HoldCount, cNow.SellCount, false),
            ConsensusMinus14D = cPrior is null ? null : new ConsensusWindow(cPrior.BuyCount, cPrior.HoldCount, cPrior.SellCount, false),
            ConsensusTopNow = cTop is null ? null : new ConsensusWindow(cTop.BuyCount, cTop.HoldCount, cTop.SellCount, true),
            InsiderEvents = d.InsiderTx
                .Where(t => t.TransactionDate > date.AddDays(-InsiderEventWindow) && t.TransactionDate <= date)
                .Select(t => new InsiderEvent(t.TransactionDate, t.TransactionType, t.ActionType, t.SharesAmount, t.InsiderRole))
                .ToList(),
            Options = optsNow is null ? null : new OptionsSnapshot(optsNow.Date, optsNow.PutCallRatio, optsNow.CallVolume, optsNow.PutVolume, optsNow.ImpliedVolatility),
            OptionsMinus5D = optsMinus5 is null ? null : new OptionsSnapshot(optsMinus5.Date, optsMinus5.PutCallRatio, optsMinus5.CallVolume, optsMinus5.PutVolume, optsMinus5.ImpliedVolatility),
            OptionsLast20D = optsBefore.Take(OptionsWindow)
                .Select(o => new OptionsSnapshot(o.Date, o.PutCallRatio, o.CallVolume, o.PutVolume, o.ImpliedVolatility))
                .ToList(),
            HedgeFundHistory = hfBefore
                .Select(h => new HedgeFundSnapshot(h.TotalHolders, h.HoldersChange, h.TotalShares, h.SharesChange))
                .ToList(),
            Earnings = new EarningsContext
            {
                LastEpsSurprisePct = lastEarning?.EpsSurprisePercent,
                LastRevSurprisePct = lastEarning?.RevenueSurprisePercent,
                EpsBeatStreak = epsBeat,
                RevBeatStreak = revBeat,
                LastReportedDate = lastEarning?.ReportedDate,
                NextExpectedDate = lastEarning?.ReportedDate?.AddDays(91),
                AvgEpsSurprisePct3Q = earnBefore.Count > 0
                    ? earnBefore.Take(3).Average(e => e.EpsSurprisePercent ?? 0)
                    : null,
                EarningsBothBeat = lastEarning?.EpsSurprisePercent > 0 && lastEarning?.RevenueSurprisePercent > 0,
            },
            Dividend = ComputeDividendContext(d.Dividends, nextDiv, lastDiv),
            ShortInterestHistory = d.ShortInterests
                .Where(si => si.SettlementDate <= date)
                .Select(si => new ShortInterestEvent(
                    si.SettlementDate,
                    si.CurrentShortPositionQuantity,
                    si.AverageDailyVolumeQuantity,
                    si.DaysToCoverQuantity,
                    si.ChangePercent))
                .ToList(),
            Prices30D = pricesBefore.Select(p => new DailyPrice(p.Date, p.Close, p.Volume)).ToList(),
            RsRating = rsRating,
            HasDrugPipeline = d.HasDrugPipeline,
        };
    }

    private static DividendContext? ComputeDividendContext(
        List<BullMonitor.Data.Abstractions.Entities.TipRanksDividend> dividends,
        BullMonitor.Data.Abstractions.Entities.TipRanksDividend? nextDiv,
        BullMonitor.Data.Abstractions.Entities.TipRanksDividend? lastDiv)
    {
        if (nextDiv is null && lastDiv is null) return null;

        var regular = dividends
            .Where(d => !string.Equals(d.Frequency, "special", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(d => d.ExDate)
            .ToList();

        var raiseStreak = 0;
        for (var i = 0; i < regular.Count - 1; i++)
        {
            if (regular[i].Amount > regular[i + 1].Amount) raiseStreak++;
            else break;
        }

        double? lastRaisePct = null;
        if (regular.Count >= 2 && regular[1].Amount is { } prev && prev != 0)
            lastRaisePct = (double)((regular[0].Amount ?? 0m) - prev) / (double)prev;

        var isSpecial = string.Equals(lastDiv?.Frequency, "special", StringComparison.OrdinalIgnoreCase);

        return new DividendContext
        {
            Yield = nextDiv?.Yield ?? lastDiv?.Yield,
            NextExDate = nextDiv?.ExDate,
            RaiseStreakCount = raiseStreak,
            LastDividendRaisePct = lastRaisePct,
            IsSpecialDividend = isSpecial,
        };
    }

    private static int BeatStreak(
        List<BullMonitor.Data.Abstractions.Entities.TipRanksEarningsRecord> sorted,
        Func<BullMonitor.Data.Abstractions.Entities.TipRanksEarningsRecord, bool> predicate)
    {
        var streak = 0;
        foreach (var e in sorted) { if (predicate(e)) streak++; else break; }
        return streak;
    }
}
