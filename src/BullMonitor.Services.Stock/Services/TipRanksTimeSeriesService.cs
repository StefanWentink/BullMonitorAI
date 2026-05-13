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
/// Appends new rows to the seven TipRanks time-series tables.
/// Each method queries existing natural keys once, then bulk-inserts only the rows
/// that are not yet persisted — existing historical rows are never touched.
/// </summary>
internal sealed class TipRanksTimeSeriesService(
    IEntityQuery<TipRanksAnalystRating> AnalystRatingQuery,
    IEntityRepositoryService<TipRanksAnalystRating> AnalystRatingRepo,
    IEntityQuery<TipRanksConsensusSnapshot> ConsensusQuery,
    IEntityRepositoryService<TipRanksConsensusSnapshot> ConsensusRepo,
    IEntityQuery<TipRanksEarningsRecord> EarningsQuery,
    IEntityRepositoryService<TipRanksEarningsRecord> EarningsRepo,
    IEntityQuery<TipRanksInsiderTransaction> InsiderQuery,
    IEntityRepositoryService<TipRanksInsiderTransaction> InsiderRepo,
    IEntityQuery<TipRanksInsiderMonthlySummary> InsiderMonthlyQuery,
    IEntityRepositoryService<TipRanksInsiderMonthlySummary> InsiderMonthlyRepo,
    IEntityQuery<TipRanksHedgeFundActivity> HedgeFundQuery,
    IEntityRepositoryService<TipRanksHedgeFundActivity> HedgeFundRepo,
    IEntityQuery<TipRanksDividend> DividendQuery,
    IEntityRepositoryService<TipRanksDividend> DividendRepo,
    IEntityQuery<TipRanksOptionsActivity> OptionsQuery,
    IEntityRepositoryService<TipRanksOptionsActivity> OptionsRepo,
    IEntityQuery<TipRanksDrugPipelineEntry> DrugPipelineQuery,
    IEntityRepositoryService<TipRanksDrugPipelineEntry> DrugPipelineRepo,
    IEntityQuery<TipRanksKpi> KpiQuery,
    IEntityRepositoryService<TipRanksKpi> KpiRepo,
    IEntityQuery<TipRanksBuyback> BuybackQuery,
    IEntityRepositoryService<TipRanksBuyback> BuybackRepo,
    IEntityQuery<TipRanksBloggerPost> BloggerPostQuery,
    IEntityRepositoryService<TipRanksBloggerPost> BloggerPostRepo,
    IEntityQuery<TipRanksMediaCoverage> MediaCoverageQuery,
    IEntityRepositoryService<TipRanksMediaCoverage> MediaCoverageRepo,
    ILogger<TipRanksTimeSeriesService> Logger)
    : ITipRanksTimeSeriesService
{
    public async Task SyncAsync(
        TipRanksData data,
        int stockId,
        CancellationToken cancellationToken)
    {
        await RunStep("analyst-ratings", stockId, () => SyncAnalystRatings(data.RatingEvents, stockId, cancellationToken));
        await RunStep("consensus", stockId, () => SyncConsensusSnapshots(data.ConsensusHistory, stockId, cancellationToken));
        await RunStep("earnings", stockId, () => SyncEarnings(data.EarningsCalendar, stockId, cancellationToken));
        await RunStep("insider-tx", stockId, () => SyncInsiderTransactions(data.InsiderTransactions, stockId, cancellationToken));
        await RunStep("insider-monthly", stockId, () => SyncInsiderMonthlySummaries(data.InsiderMonthlySummaries, stockId, cancellationToken));
        await RunStep("hedge-fund", stockId, () => SyncHedgeFundActivity(data.HedgeFundActivity, stockId, cancellationToken));
        await RunStep("dividends", stockId, () => SyncDividends(data.Dividends, stockId, cancellationToken));
        await RunStep("options", stockId, () => SyncOptionsActivity(data.OptionsActivity, stockId, cancellationToken));
        await RunStep("drug-pipeline", stockId, () => SyncDrugPipeline(data.DrugPipeline, stockId, cancellationToken));
        await RunStep("kpis", stockId, () => SyncKpis(data.Kpis, stockId, cancellationToken));
        await RunStep("buybacks", stockId, () => SyncBuybacks(data.Buybacks, stockId, cancellationToken));
        await RunStep("blogger-posts", stockId, () => SyncBloggerPosts(data.BloggerPosts, stockId, cancellationToken));
        await RunStep("media-coverage", stockId, () => SyncMediaCoverage(data.MediaCoverage, stockId, cancellationToken));
    }

    private async Task RunStep(string name, int stockId, Func<Task> step)
    {
        Logger.LogDebug("TipRanks time-series [{Step}] starting for stockId={StockId}", name, stockId);
        try
        {
            await step();
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "TipRanks time-series [{Step}] failed for stockId={StockId}",
                name, stockId);
            throw;
        }
    }

    private async Task SyncAnalystRatings(
        IReadOnlyList<RatingEvent> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        // Rows with a known ExternalId are deduplicated by that id.
        // Rows without an ExternalId are not inserted (no reliable natural key).
        var withId = incoming.Where(r => r.ExternalId is not null).ToList();
        if (withId.Count == 0) return;

        var existingCommand = new QueryCommand<TipRanksAnalystRating, string>
        {
            Projection = x => x.ExternalId!
        };
        existingCommand.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        var existingIds = (await AnalystRatingQuery.Get(existingCommand, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var toInsert = withId
            .Where(r => !existingIds.Contains(r.ExternalId!))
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

        if (toInsert.Count == 0) return;

        try
        {
            await AnalystRatingRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} analyst ratings for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncConsensusSnapshots(
        IReadOnlyList<ConsensusSnapshot> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var consensusCommand = new QueryCommand<TipRanksConsensusSnapshot>();
        consensusCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await ConsensusQuery.Get(consensusCommand, cancellationToken))
            .Select(x => (x.Date, x.IsTopAnalysts))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(s => (s.Date, s.IsTopAnalysts))
            .Where(s => !existing.Contains((s.Date, s.IsTopAnalysts)))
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

        if (toInsert.Count == 0) return;

        try
        {
            await ConsensusRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }
        Logger.LogDebug("Inserted {Count} consensus snapshots for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncEarnings(
        IReadOnlyList<EarningsRecordData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var earningsCommand = new QueryCommand<TipRanksEarningsRecord>();
        earningsCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await EarningsQuery.Get(earningsCommand, cancellationToken))
            .Select(x => (x.FiscalYear, x.FiscalQuarter))
            .ToHashSet();

        var toInsert = incoming
            .Where(r => r.FiscalYear.HasValue && r.FiscalQuarter.HasValue)
            .DistinctBy(r => (r.FiscalYear, r.FiscalQuarter))
            .Where(r => !existing.Contains((r.FiscalYear!.Value, r.FiscalQuarter!.Value)))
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

        if (toInsert.Count == 0) return;

        try
        {
            await EarningsRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} earnings records for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncInsiderTransactions(
        IReadOnlyList<InsiderTransactionRecord> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var insiderCommand = new QueryCommand<TipRanksInsiderTransaction, string>
        {
            Projection = x => x.ExternalId!
        };
        insiderCommand.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        var existingIds = (await InsiderQuery
                .Get(insiderCommand, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        // Rows without an ExternalId are skipped — they lack a reliable natural key for idempotent inserts.
        var toInsert = incoming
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

        if (toInsert.Count == 0) return;

        try
        {
            await InsiderRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} insider transactions for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncHedgeFundActivity(
        IReadOnlyList<HedgeFundActivityData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var hedgeFundCommand = new QueryCommand<TipRanksHedgeFundActivity, DateOnly>
        {
            Projection = x => x.Date
        };
        hedgeFundCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await HedgeFundQuery.Get(hedgeFundCommand, cancellationToken))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(r => r.Date)
            .Where(r => !existing.Contains(r.Date))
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

        if (toInsert.Count == 0) return;

        try
        {
            await HedgeFundRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} hedge-fund activity rows for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncDividends(
        IReadOnlyList<DividendData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var dividendCommand = new QueryCommand<TipRanksDividend, DateOnly>
        {
            Projection = x => x.Date
        };
        dividendCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await DividendQuery.Get(dividendCommand, cancellationToken))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(r => r.ExDate)
            .Where(r => !existing.Contains(r.ExDate))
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

        if (toInsert.Count == 0) return;

        try
        {
            await DividendRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} dividend rows for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncOptionsActivity(
        IReadOnlyList<OptionsActivityData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var optionsCommand = new QueryCommand<TipRanksOptionsActivity, DateOnly>
        {
            Projection = x => x.Date
        };
        optionsCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await OptionsQuery.Get(optionsCommand, cancellationToken))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(r => r.Date)
            .Where(r => !existing.Contains(r.Date))
            .Select(r => new TipRanksOptionsActivity
            {
                StockId = stockId,
                Date = r.Date,
                PutCallRatio = r.PutCallRatio,
                CallVolume = r.CallVolume,
                PutVolume = r.PutVolume,
                ImpliedVolatility = r.ImpliedVolatility,
            })
            .ToList();

        if (toInsert.Count == 0) return;

        try
        {
            await OptionsRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} options-activity rows for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncDrugPipeline(
        IReadOnlyList<DrugPipelineData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        // Dedup key: (StockId, Name, Stage) — tracks each compound at its current phase.
        var drugCommand = new QueryCommand<TipRanksDrugPipelineEntry>();
        drugCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await DrugPipelineQuery.Get(drugCommand, cancellationToken))
            .Select(x => (x.Name, x.Stage))
            .ToHashSet();

        var toInsert = incoming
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

        if (toInsert.Count == 0) return;

        try
        {
            await DrugPipelineRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} drug-pipeline entries for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncInsiderMonthlySummaries(
        IReadOnlyList<InsiderMonthlySummary> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var command = new QueryCommand<TipRanksInsiderMonthlySummary, DateOnly>
        {
            Projection = x => x.Date
        };
        command.AddCondition(x => x.StockId == stockId);
        var existing = (await InsiderMonthlyQuery.Get(command, cancellationToken))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(s => s.Date)
            .Where(s => !existing.Contains(s.Date))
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

        if (toInsert.Count == 0) return;

        try
        {
            await InsiderMonthlyRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} insider monthly summaries for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncKpis(
        IReadOnlyList<KpiDataPoint> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var kpiCommand = new QueryCommand<TipRanksKpi>();
        kpiCommand.AddCondition(x => x.StockId == stockId);
        var existing = (await KpiQuery.Get(kpiCommand, cancellationToken))
            .Select(x => (x.KpiGroup, x.MetricName, x.Date))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(k => (k.KpiGroup, k.MetricName, k.Date))
            .Where(k => !existing.Contains((k.KpiGroup, k.MetricName, k.Date)))
            .Select(k => new TipRanksKpi
            {
                StockId = stockId,
                KpiGroup = k.KpiGroup,
                MetricName = k.MetricName,
                DataType = k.DataType,
                Date = k.Date,
                Value = k.Value,
            })
            .ToList();

        if (toInsert.Count == 0) return;

        try
        {
            await KpiRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} KPI data points for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncBuybacks(
        IReadOnlyList<BuybackData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var command = new QueryCommand<TipRanksBuyback, DateOnly>
        {
            Projection = x => x.Date
        };
        command.AddCondition(x => x.StockId == stockId);
        var existing = (await BuybackQuery.Get(command, cancellationToken))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(b => b.Date)
            .Where(b => !existing.Contains(b.Date))
            .Select(b => new TipRanksBuyback
            {
                StockId = stockId,
                Date = b.Date,
                Value = b.Value,
            })
            .ToList();

        if (toInsert.Count == 0) return;

        try
        {
            await BuybackRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} buyback entries for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncBloggerPosts(
        IReadOnlyList<BloggerPostRecord> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var withId = incoming.Where(r => r.ExternalId is not null).ToList();
        if (withId.Count == 0) return;

        var command = new QueryCommand<TipRanksBloggerPost, string>
        {
            Projection = x => x.ExternalId!
        };
        command.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        var existingIds = (await BloggerPostQuery.Get(command, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var toInsert = withId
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

        if (toInsert.Count == 0) return;

        try
        {
            await BloggerPostRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} blogger posts for stockId={StockId}", toInsert.Count, stockId);
    }

    private async Task SyncMediaCoverage(
        IReadOnlyList<MediaCoverageData> incoming,
        int stockId,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var command = new QueryCommand<TipRanksMediaCoverage, DateOnly>
        {
            Projection = x => x.Date
        };
        command.AddCondition(x => x.StockId == stockId);
        var existing = (await MediaCoverageQuery.Get(command, cancellationToken))
            .ToHashSet();

        var toInsert = incoming
            .DistinctBy(c => c.Date)
            .Where(c => !existing.Contains(c.Date))
            .Select(c => new TipRanksMediaCoverage
            {
                StockId = stockId,
                Date = c.Date,
                BuyCount = c.BuyCount,
                NeutralCount = c.NeutralCount,
                SellCount = c.SellCount,
            })
            .ToList();

        if (toInsert.Count == 0) return;

        try
        {
            await MediaCoverageRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} media coverage entries for stockId={StockId}", toInsert.Count, stockId);
    }

    private static double? Surprise(double? actual, double? estimate)
    {
        if (actual is null || estimate is null || estimate == 0) return null;
        return (actual.Value - estimate.Value) / Math.Abs(estimate.Value);
    }
}
