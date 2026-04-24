using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Expressions;
using BullMonitor.Data.EF.Extensions;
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
        var stockIds = await GetStockIds(cancellationToken);

        // One snapshot per ISO week per stock — avoids 1M+ rows of repeated identical features.
        // We snap to Monday so cross-sectional labels are computed on a consistent cadence.
        var weeklyMondays = Enumerable
            .Range(0, (to.DayNumber - from.DayNumber) + 1)
            .Select(i => from.AddDays(i))
            .Where(d => d.DayOfWeek == DayOfWeek.Monday)
            .ToList();

        var dataFrom = from.AddDays(-(Math.Max(AnalystEventWindow, InsiderEventWindow) + 5));
        var dataTo = to.AddDays(ForwardLabel28D + 5);

        // Bulk load: 10 queries total instead of N×10 per-stock round-trips.
        var allData = await LoadAllAsync(stockIds.Select(s => s.Id).ToList(), dataFrom, dataTo, cancellationToken);

        var rows = new List<MlRawTrainingRow>(stockIds.Count * weeklyMondays.Count);
        foreach (var stock in stockIds)
        {
            if (!allData.TryGetValue(stock.Id, out var data)) continue;
            foreach (var date in weeklyMondays)
            {
                var row = Build(stock.Id, stock.Symbol, date, data, rsRating: null, forward: true);
                if (row is not null) rows.Add(row);
            }
        }

        return rows;
    }

    public async Task<List<MlRawTrainingRow>> GetInferenceRowsAsync(
        DateOnly referenceDate,
        CancellationToken cancellationToken)
    {
        var stockIds = await GetStockIds(cancellationToken);

        var dataFrom = referenceDate.AddDays(-(Math.Max(AnalystEventWindow, InsiderEventWindow) + 5));
        var rows = new List<MlRawTrainingRow>(stockIds.Count);

        foreach (var stock in stockIds)
        {
            var data = await LoadAsync(stock.Id, dataFrom, referenceDate, cancellationToken);
            if (data.Prices.Count == 0 && data.AnalystEvents.Count == 0) continue;
            var row = Build(stock.Id, stock.Symbol, referenceDate, data, rsRating: null, forward: false);
            if (row is not null) rows.Add(row);
        }
        return rows;
    }

    // ── Private data bag ─────────────────────────────────────────────────────

    private sealed record StockData(
        List<Abstractions.Entities.TipRanksAnalystRating> AnalystEvents,
        List<Abstractions.Entities.TipRanksConsensusSnapshot> Consensus,
        List<Abstractions.Entities.TipRanksInsiderTransaction> InsiderTx,
        List<Abstractions.Entities.TipRanksOptionsActivity> Options,
        List<Abstractions.Entities.TipRanksHedgeFundActivity> HedgeFund,
        List<Abstractions.Entities.TipRanksEarningsRecord> Earnings,
        List<Abstractions.Entities.TipRanksDividend> Dividends,
        List<Abstractions.Entities.StockPrice> Prices,
        List<Abstractions.Entities.FinraShortInterest> ShortInterests,
        bool HasDrugPipeline);

    private async Task<Dictionary<int, StockData>> LoadAllAsync(
        IReadOnlyList<int> stockIds,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // Extra lookback needed so the earliest snapshot date in the training window
        // can still see analyst/insider/HF/dividend history before `from`.
        var historyFloor = from.AddDays(-500);

        // Extend timeout — bulk training load can return millions of rows across 10 queries.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));

        // ── 10 bulk queries — one per entity type ─────────────────────────────
        // No per-stock IN(...) filter: the date range is the primary filter and
        // avoids large IN clauses for databases with 500+ active stocks.
        var analysts = await db
            .Set<Abstractions.Entities.TipRanksAnalystRating>()
            .GetDictionary(from, to.AddDays(60), cancellationToken);

        var consensus = await db
            .Set<Abstractions.Entities.TipRanksConsensusSnapshot>()
            .GetDictionary(from, to.AddDays(60), cancellationToken);

        var insiders = await db
            .Set<Abstractions.Entities.TipRanksInsiderTransaction>()
            .GetDictionary(from, to.AddDays(60), cancellationToken);

        var options = await db
            .Set<Abstractions.Entities.TipRanksOptionsActivity>()
            .GetDictionary(from, to.AddDays(60), cancellationToken);

        var hedgefunds = await db
            .Set<Abstractions.Entities.TipRanksHedgeFundActivity>()
            .GetDictionary(historyFloor, to.AddDays(60), cancellationToken);

        var earnings = await db
            .Set<Abstractions.Entities.TipRanksEarningsRecord>().AsNoTracking()
            .Where(h => h.Date <= to)
            .OrderBy(h => h.Date)
            .GroupBy(r => r.StockId)
            .ToDictionaryAsync(g => g.Key, g => g.ToList(), cancellationToken);

        var dividends = await db
            .Set<Abstractions.Entities.TipRanksDividend>()
            .GetDictionary(historyFloor, to.AddDays(60), cancellationToken);

        var prices = await db
            .Set<Abstractions.Entities.StockPrice>()
            .GetDictionary(from, to.AddDays(60), cancellationToken);

        var drugSet = (await db
                .Set<Abstractions.Entities.TipRanksDrugPipelineEntry>()
                .AsNoTracking()
                .Where(StockExpressionFilters.IsActivePipeline)
                .Select(p => p.StockId).Distinct()
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var shortInterests = await db
            .Set<Abstractions.Entities.FinraShortInterest>()
            .GetDictionary(from, to.AddDays(60), cancellationToken);

        return stockIds.ToDictionary(
            id => id,
            id => new StockData(
                analysts.GetValueOrDefault(id, []),
                consensus.GetValueOrDefault(id, []),
                insiders.GetValueOrDefault(id, []),
                options.GetValueOrDefault(id, []),
                hedgefunds.GetValueOrDefault(id, []),
                earnings.GetValueOrDefault(id, []),
                dividends.GetValueOrDefault(id, []),
                prices.GetValueOrDefault(id, []),
                shortInterests.GetValueOrDefault(id, []),
                drugSet.Contains(id)));
    }

    private async Task<StockData> LoadAsync(
        int stockId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // AsSplitQuery: one SELECT per Include instead of one giant cartesian JOIN.
        // Without it, 250 prices × 100 analyst ratings × 30 insiders = tens of thousands
        // of duplicate rows transferred for a single stock.
        var stock = await db.Stocks
            .Where(s => s.Id == stockId)
            .Include(s => s.AnalystRatings
                .Where(r => r.Date >= from && r.Date <= to))
            .Include(s => s.ConsensusSnapshots
                .Where(c => c.Date >= from && c.Date <= to)
                .OrderBy(c => c.Date))
            .Include(s => s.InsiderTransactions
                .Where(t => t.Date >= from && t.Date <= to))
            .Include(s => s.OptionsActivities
                .Where(o => o.Date >= from && o.Date <= to)
                .OrderBy(o => o.Date))
            .Include(s => s.HedgeFundActivities
                .Where(h => h.Date <= to)
                .OrderBy(h => h.Date))
            .Include(s => s.EarningsRecords
                .OrderByDescending(e => e.Date))
            .Include(s => s.Dividends
                .OrderBy(d => d.Date))
            .Include(s => s.Prices
                .Where(p => p.Date >= from && p.Date <= to)
                .OrderBy(p => p.Date))
            .Include(s => s.ShortInterests
                .Where(si => si.Date <= to)
                .OrderByDescending(si => si.Date)
                .Take(12))
            .Include(s => s.DrugPipelineEntries
                .AsQueryable()
                .Where(StockExpressionFilters.IsActivePipeline)
                .Take(1))
            .AsSplitQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (stock is null)
            return new StockData([], [], [], [], [], [], [], [], [], false);

        return new StockData(
            stock.AnalystRatings.ToList(),
            stock.ConsensusSnapshots.ToList(),
            stock.InsiderTransactions.ToList(),
            stock.OptionsActivities.ToList(),
            stock.HedgeFundActivities.ToList(),
            stock.EarningsRecords.ToList(),
            stock.Dividends.ToList(),
            stock.Prices.ToList(),
            stock.ShortInterests.ToList(),
            stock.DrugPipelineEntries.Any());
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

        var earnBefore = d.Earnings.Where(e => e.Date.HasValue && e.Date <= date).ToList();
        var lastEarning = earnBefore.FirstOrDefault();
        var epsBeat = BeatStreak(earnBefore, e => e.EpsSurprisePercent > 0);
        var revBeat = BeatStreak(earnBefore, e => e.RevenueSurprisePercent > 0);

        var nextDiv = d.Dividends.Where(dv => dv.Date > date && dv.Date <= date.AddDays(60)).MinBy(dv => dv.Date);
        var lastDiv = d.Dividends.LastOrDefault(dv => dv.Date <= date);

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
                .Where(e => e.Date > date.AddDays(-AnalystEventWindow) && e.Date <= date)
                .Select(e => new AnalystEvent(e.Date, e.NewRating, e.Action,
                                              e.PriceTarget, e.PreviousPriceTarget, e.AnalystRank, e.AnalystSuccessRate))
                .ToList(),
            ConsensusNow = cNow is null ? null : new ConsensusWindow(cNow.BuyCount, cNow.HoldCount, cNow.SellCount, false),
            ConsensusMinus14D = cPrior is null ? null : new ConsensusWindow(cPrior.BuyCount, cPrior.HoldCount, cPrior.SellCount, false),
            ConsensusTopNow = cTop is null ? null : new ConsensusWindow(cTop.BuyCount, cTop.HoldCount, cTop.SellCount, true),
            InsiderEvents = d.InsiderTx
                .Where(t => t.Date > date.AddDays(-InsiderEventWindow) && t.Date <= date)
                .Select(t => new InsiderEvent(t.Date, t.TransactionType, t.ActionType, t.SharesAmount, t.InsiderRole))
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
                LastReportedDate = lastEarning?.Date,
                NextExpectedDate = lastEarning?.Date?.AddDays(91),
                AvgEpsSurprisePct3Q = earnBefore.Count > 0
                    ? earnBefore.Take(3).Average(e => e.EpsSurprisePercent ?? 0)
                    : null,
                EarningsBothBeat = lastEarning?.EpsSurprisePercent > 0 && lastEarning?.RevenueSurprisePercent > 0,
            },
            Dividend = ComputeDividendContext(d.Dividends, nextDiv, lastDiv),
            ShortInterestHistory = d.ShortInterests
                .Where(si => si.Date <= date)
                .Select(si => new ShortInterestEvent(
                    si.Date,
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
        List<Abstractions.Entities.TipRanksDividend> dividends,
        Abstractions.Entities.TipRanksDividend? nextDiv,
        Abstractions.Entities.TipRanksDividend? lastDiv)
    {
        if (nextDiv is null && lastDiv is null) return null;

        var regular = dividends
            .Where(d => !string.Equals(d.Frequency, "special", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(d => d.Date)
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
            NextExDate = nextDiv?.Date,
            RaiseStreakCount = raiseStreak,
            LastDividendRaisePct = lastRaisePct,
            IsSpecialDividend = isSpecial,
        };
    }

    private static int BeatStreak(
        List<Abstractions.Entities.TipRanksEarningsRecord> sorted,
        Func<Abstractions.Entities.TipRanksEarningsRecord, bool> predicate)
    {
        var streak = 0;
        foreach (var e in sorted) { if (predicate(e)) streak++; else break; }
        return streak;
    }

    private async Task<List<(int Id, string Symbol)>> GetStockIds(CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var rows = await db
            .Stocks
            .AsNoTracking()
            .Where(s => s.IsActive)
            .Where(s => !s.ProviderAvailabilities.Any(a => !a.IsKnown && a.ProviderName == ProviderName.TipRanks))
            .Select(s => new { s.Id, s.Symbol })
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => (x.Id, x.Symbol))
            .ToList();
    }
}
