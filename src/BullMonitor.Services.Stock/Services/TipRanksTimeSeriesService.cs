using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Appends new rows to the TipRanks time-series tables.
/// Uses a single upfront watermark query (1 DB round-trip) to determine the latest
/// stored date per table, then pre-filters incoming data and skips tables entirely
/// when no new data exists. Only ExternalId-based tables and DrugPipeline still
/// need per-table dedup queries, narrowed to recent dates only.
/// </summary>
internal sealed class TipRanksTimeSeriesService(
    ITipRanksTimeSeriesWatermarkQuery WatermarkQuery,
    IEntityQuery<TipRanksAnalystRating> AnalystRatingQuery,
    IEntityRepositoryService<TipRanksAnalystRating> AnalystRatingRepo,
    IEntityQuery<TipRanksConsensusSnapshot> ConsensusQuery,
    IEntityRepositoryService<TipRanksConsensusSnapshot> ConsensusRepo,
    IEntityQuery<TipRanksEarningsRecord> EarningsQuery,
    IEntityRepositoryService<TipRanksEarningsRecord> EarningsRepo,
    IEntityQuery<TipRanksEstimateRevision> EstimateRevisionQuery,
    IEntityRepositoryService<TipRanksEstimateRevision> EstimateRevisionRepo,
    IEntityQuery<TipRanksInsiderTransaction> InsiderQuery,
    IEntityRepositoryService<TipRanksInsiderTransaction> InsiderRepo,
    IEntityRepositoryService<TipRanksInsiderMonthlySummary> InsiderMonthlyRepo,
    IEntityRepositoryService<TipRanksHedgeFundActivity> HedgeFundRepo,
    IEntityRepositoryService<TipRanksDividend> DividendRepo,
    IEntityQuery<TipRanksOptionsActivity> OptionsQuery,
    IEntityRepositoryService<TipRanksOptionsActivity> OptionsRepo,
    IEntityQuery<TipRanksDrugPipelineEntry> DrugPipelineQuery,
    IEntityRepositoryService<TipRanksDrugPipelineEntry> DrugPipelineRepo,
    IEntityQuery<TipRanksKpi> KpiQuery,
    IEntityRepositoryService<TipRanksKpi> KpiRepo,
    IEntityRepositoryService<TipRanksBuyback> BuybackRepo,
    IEntityQuery<TipRanksBloggerPost> BloggerPostQuery,
    IEntityRepositoryService<TipRanksBloggerPost> BloggerPostRepo,
    IEntityRepositoryService<TipRanksMediaCoverage> MediaCoverageRepo,
    IEntityQuery<TipRanksQuarterlyRatio> QuarterlyRatioQuery,
    IEntityRepositoryService<TipRanksQuarterlyRatio> QuarterlyRatioRepo,
    ILogger<TipRanksTimeSeriesService> Logger)
    : ITipRanksTimeSeriesService
{
    public async Task SyncAsync(
        TipRanksData data,
        int stockId,
        CancellationToken cancellationToken)
    {
        var watermarks = await WatermarkQuery.GetWatermarks(stockId, cancellationToken);

        // Phase 1: Run all dedup queries + prepare insert lists in parallel.
        // Each method returns the entities to insert (empty list if nothing new).
        var analystTask = PrepareAnalystRatings(data.RatingEvents, stockId, watermarks.AnalystRatingMaxDate, cancellationToken);
        var consensusTask = PrepareConsensusSnapshots(data.ConsensusHistory, stockId, watermarks.ConsensusMaxDate, cancellationToken);
        var earningsTask = PrepareEarnings(data.EarningsCalendar, stockId, watermarks.EarningsMaxDate, cancellationToken);
        var estimateRevisionTask = PrepareEstimateRevisions(data.EarningsCalendar, stockId, cancellationToken);
        var insiderTxTask = PrepareInsiderTransactions(data.InsiderTransactions, stockId, watermarks.InsiderTransactionMaxDate, cancellationToken);
        var bloggerTask = PrepareBloggerPosts(data.BloggerPosts, stockId, watermarks.BloggerPostMaxDate, cancellationToken);
        var drugTask = PrepareDrugPipeline(data.DrugPipeline, stockId, cancellationToken);
        var kpiTask = PrepareKpis(data.Kpis, stockId, watermarks.KpiMaxDate, cancellationToken);
        var earningsQTask = PrepareQuarterlyRatios(data.QuarterlyRatios, stockId, watermarks.QuarterlyRatioMaxDate, cancellationToken);
        var optionsTask = UpsertOptionsActivity(data.OptionsActivity, stockId, cancellationToken);

        // Pure watermark-filtered steps (no DB query needed — instant)
        var insiderMonthly = PrepareInsiderMonthlySummaries(data.InsiderMonthlySummaries, stockId, watermarks.InsiderMonthlyMaxDate);
        var hedgeFund = PrepareHedgeFundActivity(data.HedgeFundActivity, stockId, watermarks.HedgeFundMaxDate);
        var dividends = PrepareDividends(data.Dividends, stockId, watermarks.DividendMaxDate);
        var buybacks = PrepareBuybacks(data.Buybacks, stockId, watermarks.BuybackMaxDate);
        var mediaCoverage = PrepareMediaCoverage(data.MediaCoverage, stockId, watermarks.MediaCoverageMaxDate);

        await Task.WhenAll(analystTask, consensusTask, earningsTask, estimateRevisionTask, insiderTxTask, bloggerTask, drugTask, kpiTask, earningsQTask, optionsTask);

        // Phase 2: Insert all non-empty lists in parallel (each uses its own DbContext).
        // Options are handled in Phase 1 via UpsertOptionsActivity (needs query + insert/update).
        var insertTasks = new List<Task>();

        AddInsertTask(insertTasks, await analystTask, AnalystRatingRepo, "analyst-ratings", stockId, cancellationToken);
        AddInsertTask(insertTasks, await consensusTask, ConsensusRepo, "consensus", stockId, cancellationToken);
        AddInsertTask(insertTasks, await earningsTask, EarningsRepo, "earnings", stockId, cancellationToken);
        AddInsertTask(insertTasks, await estimateRevisionTask, EstimateRevisionRepo, "estimate-revisions", stockId, cancellationToken);
        AddInsertTask(insertTasks, await insiderTxTask, InsiderRepo, "insider-tx", stockId, cancellationToken);
        AddInsertTask(insertTasks, insiderMonthly, InsiderMonthlyRepo, "insider-monthly", stockId, cancellationToken);
        AddInsertTask(insertTasks, hedgeFund, HedgeFundRepo, "hedge-fund", stockId, cancellationToken);
        AddInsertTask(insertTasks, dividends, DividendRepo, "dividends", stockId, cancellationToken);
        AddInsertTask(insertTasks, await drugTask, DrugPipelineRepo, "drug-pipeline", stockId, cancellationToken);
        AddInsertTask(insertTasks, await kpiTask, KpiRepo, "kpis", stockId, cancellationToken);
        AddInsertTask(insertTasks, buybacks, BuybackRepo, "buybacks", stockId, cancellationToken);
        AddInsertTask(insertTasks, await bloggerTask, BloggerPostRepo, "blogger-posts", stockId, cancellationToken);
        AddInsertTask(insertTasks, mediaCoverage, MediaCoverageRepo, "media-coverage", stockId, cancellationToken);
        AddInsertTask(insertTasks, await earningsQTask, QuarterlyRatioRepo, "quarterly-ratios", stockId, cancellationToken);

        if (insertTasks.Count > 0)
            await Task.WhenAll(insertTasks);
    }

    private void AddInsertTask<T>(
        List<Task> tasks,
        List<T> entities,
        IEntityRepositoryService<T> repo,
        string stepName,
        int stockId,
        CancellationToken cancellationToken) where T : class
    {
        if (entities.Count == 0) return;

        tasks.Add(InsertWithLoggingAsync(repo, entities, stepName, stockId, cancellationToken));
    }

    private async Task InsertWithLoggingAsync<T>(
        IEntityRepositoryService<T> repo,
        List<T> entities,
        string stepName,
        int stockId,
        CancellationToken cancellationToken) where T : class
    {
        try
        {
            await repo.Insert(entities, cancellationToken);
            Logger.LogDebug("Inserted {Count} {Step} rows for stockId={StockId}", entities.Count, stepName, stockId);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "TipRanks time-series [{Step}] insert failed for stockId={StockId}", stepName, stockId);
            throw;
        }
    }

    private async Task<List<TipRanksAnalystRating>> PrepareAnalystRatings(
        IReadOnlyList<RatingEvent> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var withId = incoming.Where(r => r.ExternalId is not null).ToList();
        if (withId.Count == 0) return [];

        // Dedup by ExternalId (primary key from TipRanks)
        var existingCommand = new QueryCommand<TipRanksAnalystRating, string>
        {
            Projection = x => x.ExternalId!
        };
        existingCommand.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        if (watermark.HasValue)
            existingCommand.AddCondition(x => x.Date >= watermark.Value);
        var existingIds = (await AnalystRatingQuery.Get(existingCommand, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        // Also dedup by natural key (StockId, AnalystName, Date, NewRating) to catch
        // duplicate events that TipRanks sends with different ExternalIds on successive syncs.
        var naturalKeyCommand = new QueryCommand<TipRanksAnalystRating, (string AnalystName, DateOnly Date, string NewRating)>
        {
            Projection = x => new ValueTuple<string, DateOnly, string>(x.AnalystName!, x.Date, x.NewRating)
        };
        naturalKeyCommand.AddCondition(x => x.StockId == stockId && x.AnalystName != null);
        if (watermark.HasValue)
            naturalKeyCommand.AddCondition(x => x.Date >= watermark.Value);
        var existingNaturalKeys = (await AnalystRatingQuery.Get(naturalKeyCommand, cancellationToken))
            .ToHashSet();

        return withId
            .Where(r => !existingIds.Contains(r.ExternalId!))
            .Where(r => r.AnalystName is null || !existingNaturalKeys.Contains((r.AnalystName, r.Date, r.NewRating)))
            .DistinctBy(r => (r.AnalystName, r.Date, r.NewRating))
            .Select(r => new TipRanksAnalystRating
            {
                StockId = stockId,
                ExternalId = r.ExternalId,
                Date = r.Date,
                NewRating = r.NewRating,
                Action = r.Action.ToString().ToLowerInvariant(),
                PriceTarget = r.PriceTarget,
                PreviousPriceTarget = r.PreviousPriceTarget,
                AnalystFirm = r.AnalystFirm,
                AnalystName = r.AnalystName,
                AnalystRank = r.AnalystRank,
                AnalystSuccessRate = r.AnalystSuccessRate,
                AnalystAvgReturn = r.AnalystAvgReturn,
                NewsTitle = r.NewsTitle,
                NewsUrl = r.NewsUrl,
            })
            .ToList();
    }

    private async Task<List<TipRanksConsensusSnapshot>> PrepareConsensusSnapshots(
        IReadOnlyList<ConsensusSnapshot> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var candidates = watermark.HasValue
            ? incoming.Where(s => s.Date >= watermark.Value).ToList()
            : incoming.ToList();

        if (candidates.Count == 0) return [];

        var toInsert = candidates
            .DistinctBy(s => (s.Date, s.IsTopAnalysts));

        if (watermark.HasValue)
        {
            var consensusCommand = new QueryCommand<TipRanksConsensusSnapshot>();
            consensusCommand.AddCondition(x => x.StockId == stockId && x.Date == watermark.Value);
            var existingAtBoundary = (await ConsensusQuery.Get(consensusCommand, cancellationToken))
                .Select(x => (x.Date, x.IsTopAnalysts))
                .ToHashSet();

            toInsert = toInsert.Where(s => !existingAtBoundary.Contains((s.Date, s.IsTopAnalysts)));
        }

        return toInsert
            .Select(s => new TipRanksConsensusSnapshot
            {
                StockId = stockId,
                Date = s.Date,
                IsTopAnalysts = s.IsTopAnalysts,
                BuyCount = s.Buy,
                HoldCount = s.Hold,
                SellCount = s.Sell,
                StrongBuyCount = s.StrongBuy,
                StrongSellCount = s.StrongSell,
                ConsensusRating = s.ConsensusRating,
            })
            .ToList();
    }

    private async Task<List<TipRanksEarningsRecord>> PrepareEarnings(
        IReadOnlyList<EarningsRecordData> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var candidates = incoming
            .Where(r => r.FiscalYear.HasValue && r.FiscalQuarter.HasValue)
            .DistinctBy(r => (r.FiscalYear, r.FiscalQuarter))
            .ToList();

        if (candidates.Count == 0) return [];

        var existingCommand = new QueryCommand<TipRanksEarningsRecord, (int FiscalYear, int FiscalQuarter)>
        {
            Projection = x => new ValueTuple<int, int>(x.FiscalYear, x.FiscalQuarter)
        };
        existingCommand.AddCondition(x => x.StockId == stockId);

        if (watermark.HasValue)
        {
            var minFiscalYear = candidates.Min(r => r.FiscalYear!.Value);
            existingCommand.AddCondition(x => x.FiscalYear >= minFiscalYear);
        }

        var existingKeys = (await EarningsQuery.Get(existingCommand, cancellationToken))
            .ToHashSet();

        return candidates
            .Where(r => !existingKeys.Contains((r.FiscalYear!.Value, r.FiscalQuarter!.Value)))
            .Select(r => new TipRanksEarningsRecord
            {
                StockId = stockId,
                FiscalYear = r.FiscalYear!.Value,
                FiscalQuarter = r.FiscalQuarter!.Value,
                Date = r.ReportedDate,
                EpsEstimate = r.EpsEstimate,
                EpsActual = r.EpsActual,
                EpsSurprisePercent = Surprise(r.EpsActual, r.EpsEstimate),
                RevenueEstimate = r.RevenueEstimate,
                RevenueActual = r.RevenueActual,
                RevenueSurprisePercent = Surprise(r.RevenueActual, r.RevenueEstimate),
            })
            .ToList();
    }

    /// <summary>
    /// For future quarters (no actuals yet), snapshot the current consensus estimate
    /// if no snapshot exists for this Monday. Enables estimate revision velocity computation.
    /// </summary>
    private async Task<List<TipRanksEstimateRevision>> PrepareEstimateRevisions(
        IReadOnlyList<EarningsRecordData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        var futureQuarters = incoming
            .Where(r => r.FiscalYear.HasValue && r.FiscalQuarter.HasValue
                     && r.EpsActual is null
                     && (r.EpsEstimate.HasValue || r.RevenueEstimate.HasValue))
            .DistinctBy(r => (r.FiscalYear, r.FiscalQuarter))
            .ToList();

        if (futureQuarters.Count == 0) return [];

        // Align to Monday for weekly dedup
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monday = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);
        if (today.DayOfWeek == DayOfWeek.Sunday) monday = monday.AddDays(-7);

        // Check which (FY, FQ) already have a snapshot for this Monday
        var revisionCommand = new QueryCommand<TipRanksEstimateRevision, (int FiscalYear, int FiscalQuarter)>
        {
            Projection = x => new ValueTuple<int, int>(x.FiscalYear, x.FiscalQuarter)
        };
        revisionCommand.AddCondition(x => x.StockId == stockId);
        revisionCommand.AddCondition(x => x.SnapshotDate == monday);

        var existingSnapshots = (await EstimateRevisionQuery.Get(revisionCommand, cancellationToken))
            .ToHashSet();

        return futureQuarters
            .Where(r => !existingSnapshots.Contains((r.FiscalYear!.Value, r.FiscalQuarter!.Value)))
            .Select(r => new TipRanksEstimateRevision
            {
                StockId = stockId,
                FiscalYear = r.FiscalYear!.Value,
                FiscalQuarter = r.FiscalQuarter!.Value,
                SnapshotDate = monday,
                EpsEstimate = r.EpsEstimate,
                RevenueEstimate = r.RevenueEstimate,
            })
            .ToList();
    }

    private async Task<List<TipRanksInsiderTransaction>> PrepareInsiderTransactions(
        IReadOnlyList<InsiderTransactionRecord> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var insiderCommand = new QueryCommand<TipRanksInsiderTransaction, string>
        {
            Projection = x => x.ExternalId!
        };
        insiderCommand.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        if (watermark.HasValue)
            insiderCommand.AddCondition(x => x.Date >= watermark.Value);
        var existingIds = (await InsiderQuery.Get(insiderCommand, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        return incoming
            .Where(r => r.ExternalId is not null && !existingIds.Contains(r.ExternalId))
            .DistinctBy(r => r.ExternalId!)
            .Select(r => new TipRanksInsiderTransaction
            {
                StockId = stockId,
                ExternalId = r.ExternalId,
                Date = r.TransactionDate,
                TransactionType = r.TransactionType,
                ActionType = r.ActionType,
                SharesAmount = r.SharesAmount,
                InsiderName = StringUtilities.Truncate(r.InsiderName, 200),
                InsiderRole = StringUtilities.Truncate(r.InsiderRole, 100),
            })
            .ToList();
    }

    private static List<TipRanksHedgeFundActivity> PrepareHedgeFundActivity(
        IReadOnlyList<HedgeFundActivityData> incoming,
        int stockId,
        DateOnly? watermark)
    {
        if (incoming.Count == 0) return [];

        return incoming
            .DistinctBy(r => r.Date)
            .Where(r => !watermark.HasValue || r.Date > watermark.Value)
            .Select(r => new TipRanksHedgeFundActivity
            {
                StockId = stockId,
                Date = r.Date,
                TotalHolders = r.TotalHolders,
                HoldersChange = r.HoldersChange,
                TotalShares = r.TotalShares,
                SharesChange = r.SharesChange,
            })
            .ToList();
    }

    private static List<TipRanksDividend> PrepareDividends(
        IReadOnlyList<DividendData> incoming,
        int stockId,
        DateOnly? watermark)
    {
        if (incoming.Count == 0) return [];

        return incoming
            .DistinctBy(r => r.ExDate)
            .Where(r => !watermark.HasValue || r.ExDate > watermark.Value)
            .Select(r => new TipRanksDividend
            {
                StockId = stockId,
                Date = r.ExDate,
                PayDate = r.PayDate,
                Amount = r.Amount,
                Yield = r.Yield,
                Frequency = r.Frequency,
            })
            .ToList();
    }

    /// <summary>
    /// Options data is a single aggregated snapshot per sync (from ~50 unusual contracts).
    /// TipRanks returns only "today's" unusual activity, so the date is typically the same
    /// across consecutive syncs. Watermark-only filtering would block updates.
    /// Instead: query existing row for the same (StockId, Date), update if found, insert if new.
    /// </summary>
    private async Task UpsertOptionsActivity(
        IReadOnlyList<OptionsActivityData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var byDate = incoming.DistinctBy(r => r.Date).ToList();
        var dates = byDate.Select(r => r.Date).ToHashSet();

        var existingCommand = new QueryCommand<TipRanksOptionsActivity>();
        existingCommand.AddCondition(x => x.StockId == stockId && dates.Contains(x.Date));
        var existing = (await OptionsQuery.Get(existingCommand, cancellationToken))
            .ToDictionary(x => x.Date);

        var toInsert = new List<TipRanksOptionsActivity>();
        var toUpdate = new List<TipRanksOptionsActivity>();

        foreach (var r in byDate)
        {
            if (existing.TryGetValue(r.Date, out var row))
            {
                row.PutCallRatio = r.PutCallRatio;
                row.CallVolume = r.CallVolume;
                row.PutVolume = r.PutVolume;
                row.ImpliedVolatility = r.ImpliedVolatility;
                toUpdate.Add(row);
            }
            else
            {
                toInsert.Add(new TipRanksOptionsActivity
                {
                    StockId = stockId,
                    Date = r.Date,
                    PutCallRatio = r.PutCallRatio,
                    CallVolume = r.CallVolume,
                    PutVolume = r.PutVolume,
                    ImpliedVolatility = r.ImpliedVolatility,
                });
            }
        }

        if (toUpdate.Count > 0)
        {
            await OptionsRepo.Update(toUpdate, cancellationToken);
            Logger.LogDebug("Updated {Count} options rows for stockId={StockId}", toUpdate.Count, stockId);
        }

        if (toInsert.Count > 0)
        {
            await OptionsRepo.Insert(toInsert, cancellationToken);
            Logger.LogDebug("Inserted {Count} options rows for stockId={StockId}", toInsert.Count, stockId);
        }
    }

    private async Task<List<TipRanksDrugPipelineEntry>> PrepareDrugPipeline(
        IReadOnlyList<DrugPipelineData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var drugCommand = new QueryCommand<TipRanksDrugPipelineEntry>();
        drugCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await DrugPipelineQuery.Get(drugCommand, cancellationToken))
            .Select(x => (x.Name, x.Stage))
            .ToHashSet();

        return incoming
            .DistinctBy(r => (r.Name, r.Stage))
            .Where(r => !existing.Contains((r.Name, r.Stage)))
            .Select(r => new TipRanksDrugPipelineEntry
            {
                StockId   = stockId,
                Name      = StringUtilities.Truncate(r.Name, 300),
                Condition = StringUtilities.Truncate(r.Condition, 300),
                Stage     = r.Stage ?? "unknown",
                Status    = StringUtilities.Truncate(r.Status, 100),
                StudyName = StringUtilities.Truncate(r.StudyName, 500),
                Date      = r.Date,
            })
            .ToList();
    }

    private static List<TipRanksInsiderMonthlySummary> PrepareInsiderMonthlySummaries(
        IReadOnlyList<InsiderMonthlySummary> incoming,
        int stockId,
        DateOnly? watermark)
    {
        if (incoming.Count == 0) return [];

        return incoming
            .DistinctBy(s => s.Date)
            .Where(s => !watermark.HasValue || s.Date > watermark.Value)
            .Select(s => new TipRanksInsiderMonthlySummary
            {
                StockId = stockId,
                Date = s.Date,
                BuyCount = s.BuyCount,
                SellCount = s.SellCount,
                BuyAmount = s.BuyAmount,
                SellAmount = s.SellAmount,
                InformativeBuyCount = s.InformativeBuyCount,
                InformativeSellCount = s.InformativeSellCount,
                InformativeBuyAmount = s.InformativeBuyAmount,
                InformativeSellAmount = s.InformativeSellAmount,
            })
            .ToList();
    }

    private async Task<List<TipRanksKpi>> PrepareKpis(
        IReadOnlyList<KpiDataPoint> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        // Normalize strings to match DB collation (case-insensitive, trimmed).
        // TipRanks occasionally sends near-duplicates differing only in whitespace.
        var candidates = incoming
            .DistinctBy(k => (k.KpiGroup.Trim(), k.MetricName.Trim(), k.Date), KpiKeyComparer.Instance)
            .Where(k => !watermark.HasValue || k.Date >= watermark.Value)
            .ToList();

        if (candidates.Count == 0) return [];

        var existingCommand = new QueryCommand<TipRanksKpi, (string Group, string Metric, DateOnly Date)>
        {
            Projection = x => new ValueTuple<string, string, DateOnly>(x.KpiGroup, x.MetricName, x.Date)
        };
        existingCommand.AddCondition(x => x.StockId == stockId);
        if (watermark.HasValue)
            existingCommand.AddCondition(x => x.Date >= watermark.Value);

        var existingKeys = (await KpiQuery.Get(existingCommand, cancellationToken))
            .ToHashSet(KpiKeyComparer.Instance);

        return candidates
            .Where(k => !existingKeys.Contains((k.KpiGroup.Trim(), k.MetricName.Trim(), k.Date)))
            .Select(k => new TipRanksKpi
            {
                StockId = stockId,
                KpiGroup = k.KpiGroup.Trim(),
                MetricName = k.MetricName.Trim(),
                DataType = k.DataType,
                Date = k.Date,
                Value = k.Value,
            })
            .ToList();
    }

    private static List<TipRanksBuyback> PrepareBuybacks(
        IReadOnlyList<BuybackData> incoming,
        int stockId,
        DateOnly? watermark)
    {
        if (incoming.Count == 0) return [];

        return incoming
            .DistinctBy(b => b.Date)
            .Where(b => !watermark.HasValue || b.Date > watermark.Value)
            .Select(b => new TipRanksBuyback
            {
                StockId = stockId,
                Date = b.Date,
                Value = b.Value,
            })
            .ToList();
    }

    private async Task<List<TipRanksBloggerPost>> PrepareBloggerPosts(
        IReadOnlyList<BloggerPostRecord> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var withId = incoming.Where(r => r.ExternalId is not null).ToList();
        if (withId.Count == 0) return [];

        var command = new QueryCommand<TipRanksBloggerPost, string>
        {
            Projection = x => x.ExternalId!
        };
        command.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        if (watermark.HasValue)
            command.AddCondition(x => x.Date >= watermark.Value);
        var existingIds = (await BloggerPostQuery.Get(command, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        return withId
            .Where(r => !existingIds.Contains(r.ExternalId!))
            .DistinctBy(r => r.ExternalId!)
            .Select(r => new TipRanksBloggerPost
            {
                StockId = stockId,
                ExternalId = r.ExternalId,
                Date = r.Date,
                Position = r.Position,
                Action = r.Action,
                BloggerName = StringUtilities.Truncate(r.BloggerName, 200),
                BloggerFirm = StringUtilities.Truncate(r.BloggerFirm, 200),
                BloggerRank = r.BloggerRank,
                BloggerSuccessRate = r.BloggerSuccessRate,
                BloggerAvgReturn = r.BloggerAvgReturn,
                ArticleUrl = StringUtilities.Truncate(r.ArticleUrl, 1000),
                ArticleSite = StringUtilities.Truncate(r.ArticleSite, 100),
            })
            .ToList();
    }

    private static List<TipRanksMediaCoverage> PrepareMediaCoverage(
        IReadOnlyList<MediaCoverageData> incoming,
        int stockId,
        DateOnly? watermark)
    {
        if (incoming.Count == 0) return [];

        return incoming
            .DistinctBy(c => c.Date)
            .Where(c => !watermark.HasValue || c.Date > watermark.Value)
            .Select(c => new TipRanksMediaCoverage
            {
                StockId = stockId,
                Date = c.Date,
                BuyCount = c.BuyCount,
                NeutralCount = c.NeutralCount,
                SellCount = c.SellCount,
            })
            .ToList();
    }

    private async Task<List<TipRanksQuarterlyRatio>> PrepareQuarterlyRatios(
        IReadOnlyList<QuarterlyRatioData> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return [];

        var candidates = incoming
            .Where(r => r.FiscalYear > 0 && r.FiscalPeriod > 0)
            .DistinctBy(r => (r.FiscalYear, r.FiscalPeriod))
            .ToList();

        if (candidates.Count == 0) return [];

        var existingCommand = new QueryCommand<TipRanksQuarterlyRatio, (int FiscalYear, int FiscalPeriod)>
        {
            Projection = x => new ValueTuple<int, int>(x.FiscalYear, x.FiscalPeriod)
        };
        existingCommand.AddCondition(x => x.StockId == stockId);

        if (watermark.HasValue)
        {
            var minFiscalYear = candidates.Min(r => r.FiscalYear);
            existingCommand.AddCondition(x => x.FiscalYear >= minFiscalYear);
        }

        var existingKeys = (await QuarterlyRatioQuery.Get(existingCommand, cancellationToken))
            .ToHashSet();

        return candidates
            .Where(r => !existingKeys.Contains((r.FiscalYear, r.FiscalPeriod)))
            .Select(r => new TipRanksQuarterlyRatio
            {
                StockId = stockId,
                FiscalYear = r.FiscalYear,
                FiscalPeriod = r.FiscalPeriod,
                Date = r.Date,
                GrossProfitMargin = r.GrossProfitMargin,
                OperatingProfitMargin = r.OperatingProfitMargin,
                NetProfitMargin = r.NetProfitMargin,
                EbitdaMargin = r.EbitdaMargin,
                EbitMargin = r.EbitMargin,
                ReturnOnEquity = r.ReturnOnEquity,
                ReturnOnAssets = r.ReturnOnAssets,
                ReturnOnInvestedCapital = r.ReturnOnInvestedCapital,
                ReturnOnCapitalEmployed = r.ReturnOnCapitalEmployed,
                ReturnOnTangibleAssets = r.ReturnOnTangibleAssets,
                FreeCashFlowPerShare = r.FreeCashFlowPerShare,
                OperatingCashFlowPerShare = r.OperatingCashFlowPerShare,
                FreeCashFlowYield = r.FreeCashFlowYield,
                IncomeQuality = r.IncomeQuality,
                FreeCashFlowOperatingCashFlowRatio = r.FreeCashFlowOperatingCashFlowRatio,
                DebtToEquityRatio = r.DebtToEquityRatio,
                DebtToAssetsRatio = r.DebtToAssetsRatio,
                CurrentRatio = r.CurrentRatio,
                QuickRatio = r.QuickRatio,
                InterestCoverageRatio = r.InterestCoverageRatio,
                NetDebtToEbitda = r.NetDebtToEbitda,
                AssetTurnover = r.AssetTurnover,
                ReceivablesTurnover = r.ReceivablesTurnover,
                InventoryTurnover = r.InventoryTurnover,
                CashConversionCycle = r.CashConversionCycle,
                PriceToEarningsRatio = r.PriceToEarningsRatio,
                PriceToSalesRatio = r.PriceToSalesRatio,
                PriceToBookRatio = r.PriceToBookRatio,
                PriceToFreeCashFlowRatio = r.PriceToFreeCashFlowRatio,
                EvToEbitda = r.EvToEbitda,
                EvToSales = r.EvToSales,
                EarningsYield = r.EarningsYield,
                RevenuePerShare = r.RevenuePerShare,
                NetIncomePerShare = r.NetIncomePerShare,
                ShareholdersEquityPerShare = r.ShareholdersEquityPerShare,
                TangibleBookValuePerShare = r.TangibleBookValuePerShare,
                ResearchAndDevelopmentToRevenue = r.ResearchAndDevelopmentToRevenue,
                StockBasedCompensationToRevenue = r.StockBasedCompensationToRevenue,
            })
            .ToList();
    }

    private static double? Surprise(double? actual, double? estimate)
    {
        if (actual is null || estimate is null || estimate == 0) return null;
        return (actual.Value - estimate.Value) / Math.Abs(estimate.Value);
    }

    /// <summary>
    /// Case-insensitive comparer for KPI composite keys to match SQL Server's default collation.
    /// </summary>
    private sealed class KpiKeyComparer : IEqualityComparer<(string Group, string Metric, DateOnly Date)>
    {
        public static readonly KpiKeyComparer Instance = new();

        public bool Equals((string Group, string Metric, DateOnly Date) x, (string Group, string Metric, DateOnly Date) y) =>
            string.Equals(x.Group, y.Group, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Metric, y.Metric, StringComparison.OrdinalIgnoreCase) &&
            x.Date == y.Date;

        public int GetHashCode((string Group, string Metric, DateOnly Date) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Group),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Metric),
                obj.Date);
    }
}
