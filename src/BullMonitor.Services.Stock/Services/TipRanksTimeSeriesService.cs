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
    IEntityRepositoryService<TipRanksEarningsRecord> EarningsRepo,
    IEntityQuery<TipRanksInsiderTransaction> InsiderQuery,
    IEntityRepositoryService<TipRanksInsiderTransaction> InsiderRepo,
    IEntityRepositoryService<TipRanksInsiderMonthlySummary> InsiderMonthlyRepo,
    IEntityRepositoryService<TipRanksHedgeFundActivity> HedgeFundRepo,
    IEntityRepositoryService<TipRanksDividend> DividendRepo,
    IEntityRepositoryService<TipRanksOptionsActivity> OptionsRepo,
    IEntityQuery<TipRanksDrugPipelineEntry> DrugPipelineQuery,
    IEntityRepositoryService<TipRanksDrugPipelineEntry> DrugPipelineRepo,
    IEntityRepositoryService<TipRanksKpi> KpiRepo,
    IEntityRepositoryService<TipRanksBuyback> BuybackRepo,
    IEntityQuery<TipRanksBloggerPost> BloggerPostQuery,
    IEntityRepositoryService<TipRanksBloggerPost> BloggerPostRepo,
    IEntityRepositoryService<TipRanksMediaCoverage> MediaCoverageRepo,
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

        await RunStep("analyst-ratings", stockId, () => SyncAnalystRatings(data.RatingEvents, stockId, watermarks.AnalystRatingMaxDate, cancellationToken));
        await RunStep("consensus", stockId, () => SyncConsensusSnapshots(data.ConsensusHistory, stockId, watermarks.ConsensusMaxDate, cancellationToken));
        await RunStep("earnings", stockId, () => SyncEarnings(data.EarningsCalendar, stockId, watermarks.EarningsMaxDate, cancellationToken));
        await RunStep("insider-tx", stockId, () => SyncInsiderTransactions(data.InsiderTransactions, stockId, watermarks.InsiderTransactionMaxDate, cancellationToken));
        await RunStep("insider-monthly", stockId, () => SyncInsiderMonthlySummaries(data.InsiderMonthlySummaries, stockId, watermarks.InsiderMonthlyMaxDate, cancellationToken));
        await RunStep("hedge-fund", stockId, () => SyncHedgeFundActivity(data.HedgeFundActivity, stockId, watermarks.HedgeFundMaxDate, cancellationToken));
        await RunStep("dividends", stockId, () => SyncDividends(data.Dividends, stockId, watermarks.DividendMaxDate, cancellationToken));
        await RunStep("options", stockId, () => SyncOptionsActivity(data.OptionsActivity, stockId, watermarks.OptionsMaxDate, cancellationToken));
        await RunStep("drug-pipeline", stockId, () => SyncDrugPipeline(data.DrugPipeline, stockId, cancellationToken));
        await RunStep("kpis", stockId, () => SyncKpis(data.Kpis, stockId, watermarks.KpiMaxDate, cancellationToken));
        await RunStep("buybacks", stockId, () => SyncBuybacks(data.Buybacks, stockId, watermarks.BuybackMaxDate, cancellationToken));
        await RunStep("blogger-posts", stockId, () => SyncBloggerPosts(data.BloggerPosts, stockId, watermarks.BloggerPostMaxDate, cancellationToken));
        await RunStep("media-coverage", stockId, () => SyncMediaCoverage(data.MediaCoverage, stockId, watermarks.MediaCoverageMaxDate, cancellationToken));
        await RunStep("quarterly-ratios", stockId, () => SyncQuarterlyRatios(data.QuarterlyRatios, stockId, watermarks.QuarterlyRatioMaxDate, cancellationToken));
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var withId = incoming.Where(r => r.ExternalId is not null).ToList();
        if (withId.Count == 0) return;

        // Narrow the ExternalId query to only rows after the watermark
        var existingCommand = new QueryCommand<TipRanksAnalystRating, string>
        {
            Projection = x => x.ExternalId!
        };
        existingCommand.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        if (watermark.HasValue)
            existingCommand.AddCondition(x => x.Date >= watermark.Value);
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        // Pre-filter: skip rows at or before the watermark. Consensus has a composite
        // key (Date+IsTopAnalysts) so rows ON the watermark date may be partially stored.
        // Include watermark date itself to catch the missing series.
        var candidates = watermark.HasValue
            ? incoming.Where(s => s.Date >= watermark.Value).ToList()
            : incoming.ToList();

        if (candidates.Count == 0) return;

        // Fine-grained dedup only for the boundary — query only rows at the watermark date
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

        var insertList = toInsert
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

        if (insertList.Count == 0) return;

        try
        {
            await ConsensusRepo.Insert(insertList, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }
        Logger.LogDebug("Inserted {Count} consensus snapshots for stockId={StockId}", insertList.Count, stockId);
    }

    private async Task SyncEarnings(
        IReadOnlyList<EarningsRecordData> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var candidates = incoming
            .Where(r => r.FiscalYear.HasValue && r.FiscalQuarter.HasValue);

        if (watermark.HasValue)
            candidates = candidates.Where(r => r.ReportedDate is null || r.ReportedDate.Value >= watermark.Value);

        var toInsert = candidates
            .DistinctBy(r => (r.FiscalYear, r.FiscalQuarter))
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        // Narrow the ExternalId query to only rows after the watermark
        var insiderCommand = new QueryCommand<TipRanksInsiderTransaction, string>
        {
            Projection = x => x.ExternalId!
        };
        insiderCommand.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        if (watermark.HasValue)
            insiderCommand.AddCondition(x => x.Date >= watermark.Value);
        var existingIds = (await InsiderQuery.Get(insiderCommand, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
            .DistinctBy(r => r.Date)
            .Where(r => !watermark.HasValue || r.Date > watermark.Value)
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
            .DistinctBy(k => (k.KpiGroup, k.MetricName, k.Date))
            .Where(k => !watermark.HasValue || k.Date > watermark.Value)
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
            .DistinctBy(b => b.Date)
            .Where(b => !watermark.HasValue || b.Date > watermark.Value)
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var withId = incoming.Where(r => r.ExternalId is not null).ToList();
        if (withId.Count == 0) return;

        // Narrow the ExternalId query to only rows after the watermark
        var command = new QueryCommand<TipRanksBloggerPost, string>
        {
            Projection = x => x.ExternalId!
        };
        command.AddCondition(x => x.StockId == stockId && x.ExternalId != null);
        if (watermark.HasValue)
            command.AddCondition(x => x.Date >= watermark.Value);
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
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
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

    private async Task SyncQuarterlyRatios(
        IReadOnlyList<QuarterlyRatioData> incoming,
        int stockId,
        DateOnly? watermark,
        CancellationToken cancellationToken)
    {
        if (incoming.Count == 0) return;

        var toInsert = incoming
            .Where(r => r.FiscalYear > 0 && r.FiscalPeriod > 0)
            .DistinctBy(r => (r.FiscalYear, r.FiscalPeriod))
            .Where(r => !watermark.HasValue || r.Date > watermark.Value)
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

        if (toInsert.Count == 0) return;

        try
        {
            await QuarterlyRatioRepo.Insert(toInsert, cancellationToken);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, exception.Message);
            throw;
        }

        Logger.LogDebug("Inserted {Count} quarterly ratio entries for stockId={StockId}", toInsert.Count, stockId);
    }

    private static double? Surprise(double? actual, double? estimate)
    {
        if (actual is null || estimate is null || estimate == 0) return null;
        return (actual.Value - estimate.Value) / Math.Abs(estimate.Value);
    }
}
