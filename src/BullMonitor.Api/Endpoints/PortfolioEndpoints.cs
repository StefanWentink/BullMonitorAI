using BullMonitor.Api.Contracts;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;

namespace BullMonitor.Api.Endpoints;

internal static class PortfolioEndpoints
{
    internal static void MapPortfolioEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/portfolio");

        group.MapPost("/by-id/{stockId:int}", RegisterTransactionByIdAsync)
            .WithName("RegisterTransaction")
            .WithSummary("Register a buy (positive quantity) or sell (negative quantity) transaction.");

        group.MapGet("/by-id/{stockId:int}", GetPortfolioByIdAsync)
            .WithName("GetPortfolioByStockId")
            .WithSummary("Get all transactions and current position P&L for a stock.");

        group.MapGet("/", GetPortfolioSummaryAsync)
            .WithName("GetPortfolioSummary")
            .WithSummary("Get portfolio summary with unrealized P&L per position, sorted by total cost.");

        group.MapDelete("/{id:long}", DeleteTransactionAsync)
            .WithName("DeleteTransaction")
            .WithSummary("Remove a transaction by id.");

        // ── Phase 4 — Portfolio Intelligence ─────────────────────────────────────
        group.MapGet("/health", GetPositionHealthAsync)
            .WithName("GetPortfolioHealth")
            .WithSummary("All positions with thesis-integrity status (Intact / Watch / Exit), sorted by urgency.");

        group.MapGet("/health/{symbol}", GetPositionDetailAsync)
            .WithName("GetPositionDetail")
            .WithSummary("Single position with full pillar breakdown and all exit/watch signals.");

        group.MapGet("/actions", GetPortfolioActionsAsync)
            .WithName("GetPortfolioActions")
            .WithSummary("Actionable list: Exit and Watch positions paired with replacement candidates.");

        group.MapGet("/switch-analysis", GetSwitchAnalysisAsync)
            .WithName("GetSwitchAnalysis")
            .WithSummary("Head-to-head switch analysis: should I replace fromStockId with toStockId?");

        group.MapGet("/switch-opportunities", GetProactiveSwitchOpportunitiesAsync)
            .WithName("GetProactiveSwitchOpportunities")
            .WithSummary("Proactive scan: for every held position, the top upgrade candidates from the top 500 ranked stocks.");

        group.MapGet("/thesis-alerts", GetThesisAlertsAsync)
            .WithName("GetThesisAlerts")
            .WithSummary("F27.6 — Thesis degradation alerts: positions where the original buy thesis has weakened.");
    }

    private static async Task<IResult> GetPositionHealthAsync(
        IPortfolioIntelligenceService portfolioService,
        CancellationToken cancellationToken)
    {
        var positions = await portfolioService.GetPositionHealthAsync(cancellationToken);
        return Results.Ok(positions);
    }

    private static async Task<IResult> GetPositionDetailAsync(
        string symbol,
        IPortfolioIntelligenceService portfolioService,
        CancellationToken cancellationToken)
    {
        var position = await portfolioService.GetPositionAsync(symbol, cancellationToken);
        return position is null
            ? Results.NotFound(new { error = $"No open position found for '{symbol}'" })
            : Results.Ok(position);
    }

    private static async Task<IResult> GetPortfolioActionsAsync(
        IPortfolioIntelligenceService portfolioService,
        CancellationToken cancellationToken)
    {
        var actions = await portfolioService.GetPortfolioActionsAsync(cancellationToken);
        return Results.Ok(actions);
    }

    private static async Task<IResult> GetSwitchAnalysisAsync(
        int fromStockId,
        int toStockId,
        IPortfolioIntelligenceService portfolioService,
        CancellationToken cancellationToken)
    {
        var result = await portfolioService.GetSwitchAnalysisAsync(fromStockId, toStockId, cancellationToken);
        return result is null
            ? Results.NotFound(new { error = "One or both stocks not found in the current ranked universe." })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetProactiveSwitchOpportunitiesAsync(
        IPortfolioIntelligenceService portfolioService,
        CancellationToken cancellationToken)
    {
        var results = await portfolioService.GetProactiveSwitchOpportunitiesAsync(cancellationToken);
        return Results.Ok(results);
    }

    private static async Task<IResult> GetThesisAlertsAsync(
        IThesisTrackerService thesisTracker,
        CancellationToken cancellationToken)
    {
        var alerts = await thesisTracker.EvaluateAllAsync(cancellationToken);
        return Results.Ok(alerts);
    }

    private static async Task<IResult> GetPortfolioSummaryAsync(
        IEntityQueryService<StockTransaction> transactionQuery,
        IStockPriceService priceService,
        decimal eurRate,
        CancellationToken cancellationToken)
    {
        var summaryCommand = new QueryCommand<StockTransaction, TransactionSummaryProjection>
        {
            Projection = t => new TransactionSummaryProjection(
                t.StockId,
                t.Stock.Symbol,
                t.Stock.Name,
                t.Quantity,
                t.PricePerShare,
                t.TransactionDate,
                t.UsdEurRate)
        };
        summaryCommand.AddIncludes(t => t.Stock);
        var allTxns = await transactionQuery.Get(summaryCommand, cancellationToken);

        if (allTxns.Count == 0)
        {
            return Results.Ok(new PortfolioSummaryResponse(
                0m, 0m, null, null, null, null, null, null, []));
        }

        var grouped = allTxns
            .GroupBy(t => new { t.StockId, t.Symbol, t.StockName })
            .Select(g =>
            {
                var buys = g.Where(t => t.Quantity > 0).ToList();
                var netShares = g.Sum(t => t.Quantity);
                var totalBuyQty = buys.Sum(t => t.Quantity);
                var totalCostUsd = buys.Sum(t => t.Quantity * t.PricePerShare);
                var avgBuyPrice = totalBuyQty > 0 ? totalCostUsd / totalBuyQty : 0m;
                var costEur = buys.Any(b => b.UsdEurRate.HasValue)
                    ? buys.Sum(b => b.Quantity * b.PricePerShare * (b.UsdEurRate ?? eurRate))
                    : (decimal?)null;
                return new
                {
                    g.Key.StockId,
                    g.Key.Symbol,
                    g.Key.StockName,
                    NetShares = netShares,
                    AvgBuyPrice = avgBuyPrice,
                    TotalCostUsd = totalCostUsd,
                    CostEur = costEur,
                    TransactionCount = g.Count(),
                };
            })
            .OrderByDescending(p => p.TotalCostUsd)
            .ToList();

        var positions = new List<PortfolioPositionResponse>(grouped.Count);
        foreach (var pos in grouped)
        {
            var latest = pos.NetShares > 0
                ? await priceService.GetLatestForStock(pos.StockId, cancellationToken)
                : null;
            var recentPrices = pos.NetShares > 0
                ? await priceService.GetRecentForStock(pos.StockId, 31, cancellationToken)
                : [];

            positions.Add(BuildPositionResponse(
                pos.Symbol, pos.StockName, pos.StockId,
                pos.NetShares, pos.AvgBuyPrice,
                pos.TotalCostUsd, pos.CostEur,
                latest, recentPrices, eurRate, pos.TransactionCount));
        }

        var totCostUsd = positions.Sum(p => p.CostUsd);
        var totCostEur = positions.All(p => p.CostEur.HasValue) ? positions.Sum(p => p.CostEur!.Value) : (decimal?)null;
        var totValueUsd = positions.All(p => p.CurrentValueUsd.HasValue) ? positions.Sum(p => p.CurrentValueUsd!.Value) : (decimal?)null;
        var totValueEur = totValueUsd.HasValue ? totValueUsd.Value * eurRate : (decimal?)null;
        var totGainUsd = totValueUsd.HasValue ? totValueUsd.Value - totCostUsd : (decimal?)null;
        var totGainUsdPct = totGainUsd.HasValue && totCostUsd > 0 ? totGainUsd.Value / totCostUsd * 100m : (decimal?)null;
        var totGainEur = (totValueEur.HasValue && totCostEur.HasValue) ? totValueEur.Value - totCostEur.Value : (decimal?)null;
        var totGainEurPct = totGainEur.HasValue && totCostEur is > 0 ? totGainEur.Value / totCostEur.Value * 100m : (decimal?)null;

        return Results.Ok(new PortfolioSummaryResponse(
            totCostUsd, totCostEur, totValueUsd, totValueEur,
            totGainUsd, totGainUsdPct, totGainEur, totGainEurPct,
            positions));
    }

    private static async Task<IResult> RegisterTransactionByIdAsync(
        int stockId,
        RegisterTransactionRequest req,
        IEntityQueryService<Stock> stockQuery,
        IEntityRepositoryService<StockTransaction> transactionRepo,
        IStockScoreHistoryQueryService scoreHistoryQuery,
        IThesisTrackerService thesisTracker,
        CancellationToken cancellationToken)
    {
        var stockCommand = new QueryCommand<Stock>();
        stockCommand.AddCondition(s => s.Id == stockId);
        var stock = await stockQuery.Single(stockCommand, cancellationToken);

        if (stock is null)
            return Results.NotFound(new { error = $"Stock with id '{stockId}' not found" });

        if (req.Quantity == 0)
            return Results.BadRequest(new { error = "Quantity must not be zero. Use positive for buy, negative for sell." });

        if (req.PricePerShare <= 0)
            return Results.BadRequest(new { error = "PricePerShare must be greater than zero." });

        // For buy transactions, capture entry score from history (gracefully null when unavailable)
        double? entryOverallScore = null;
        int? entryRank = null;
        if (req.Quantity > 0)
        {
            var txnDate = DateOnly.FromDateTime((req.TransactionDate ?? DateTime.UtcNow).ToUniversalTime());
            var entryHistory = await scoreHistoryQuery.GetClosestPastPerStockAsync(
                txnDate, searchWindowDays: 7, cancellationToken: cancellationToken);
            if (entryHistory.TryGetValue(stockId, out var snap))
            {
                entryOverallScore = snap.FinalScore;
                entryRank = null;
            }
        }

        var entity = new StockTransaction
        {
            StockId = stock.Id,
            Quantity = req.Quantity,
            PricePerShare = req.PricePerShare,
            TransactionDate = (req.TransactionDate ?? DateTime.UtcNow).ToUniversalTime(),
            UsdEurRate = req.UsdEurRate,
            Note = req.Note,
            EntryOverallScore = entryOverallScore,
            EntryRank = entryRank,
        };

        var created = await transactionRepo.Insert(entity, cancellationToken);
        var totalUsd = created.Quantity * created.PricePerShare;
        var totalEur = created.UsdEurRate.HasValue ? totalUsd * created.UsdEurRate.Value : (decimal?)null;

        // F27.6 — Capture thesis on buy; close thesis on sell
        var thesisDate = DateOnly.FromDateTime(created.TransactionDate);
        if (created.Quantity > 0)
        {
            _ = Task.Run(async () =>
            {
                try { await thesisTracker.CaptureThesisAsync(stockId, created.PricePerShare, thesisDate, CancellationToken.None); }
                catch { /* best-effort — don't fail the transaction */ }
            });
        }
        else
        {
            _ = Task.Run(async () =>
            {
                try { await thesisTracker.CloseThesisAsync(stockId, thesisDate, CancellationToken.None); }
                catch { /* best-effort */ }
            });
        }

        return Results.Created($"/api/portfolio/by-id/{stockId}", new
        {
            created.Id,
            stock.Symbol,
            stock.Name,
            created.Quantity,
            Side = created.Quantity > 0 ? "Buy" : "Sell",
            created.PricePerShare,
            created.TransactionDate,
            created.UsdEurRate,
            TotalValueUsd = totalUsd,
            TotalValueEur = totalEur,
            created.Note,
        });
    }

    private static async Task<IResult> GetPortfolioByIdAsync(
        int stockId,
        IEntityQueryService<Stock> stockQuery,
        IEntityQueryService<StockTransaction> transactionQuery,
        IStockPriceService priceService,
        decimal eurRate = 0m,
        CancellationToken cancellationToken = default)
    {
        var stockCommand = new QueryCommand<Stock>();
        stockCommand.AddCondition(s => s.Id == stockId);
        var stock = await stockQuery.Single(stockCommand, cancellationToken);

        if (stock is null)
            return Results.NotFound(new { error = $"Stock with id '{stockId}' not found" });

        var detailCommand = new QueryCommand<StockTransaction, TransactionDetailProjection>
        {
            Projection = t => new TransactionDetailProjection(
                t.Id,
                t.Quantity,
                t.PricePerShare,
                t.TransactionDate,
                t.UsdEurRate,
                t.Note,
                t.CreatedAt)
        };
        detailCommand.AddCondition(t => t.StockId == stock.Id);
        var txns = await transactionQuery.Get(detailCommand, cancellationToken);

        var netShares = txns.Sum(t => t.Quantity);
        var buys = txns.Where(t => t.Quantity > 0).ToList();
        var totalBuyQty = buys.Sum(t => t.Quantity);
        var totalCostUsd = buys.Sum(t => t.Quantity * t.PricePerShare);
        var avgBuyPrice = totalBuyQty > 0 ? totalCostUsd / totalBuyQty : 0m;
        var costEur = buys.Any(b => b.UsdEurRate.HasValue)
            ? buys.Sum(b => b.Quantity * b.PricePerShare * (b.UsdEurRate ?? eurRate))
            : (decimal?)null;

        var latestPrice = await priceService.GetLatestForStock(stock.Id, cancellationToken);
        var recentPrices = netShares > 0 ? await priceService.GetRecentForStock(stock.Id, 31, cancellationToken) : [];

        var position = BuildPositionResponse(
            stock.Symbol, stock.Name, stock.Id,
            netShares, avgBuyPrice,
            totalCostUsd, costEur,
            latestPrice, recentPrices, eurRate, txns.Count);

        return Results.Ok(new
        {
            Symbol = stock.Symbol,
            stock.Name,
            Position = position,
            Transactions = txns.OrderByDescending(t => t.TransactionDate),
        });
    }

    private static async Task<IResult> DeleteTransactionAsync(
        long id,
        IEntityQueryService<StockTransaction> transactionQuery,
        IEntityRepositoryService<StockTransaction> transactionRepo,
        CancellationToken cancellationToken)
    {
        var txnCommand = new QueryCommand<StockTransaction>();
        txnCommand.AddCondition(t => t.Id == id);
        var txn = await transactionQuery.Single(txnCommand, cancellationToken);
        if (txn is null) return Results.NotFound(new { error = $"Transaction {id} not found" });
        await transactionRepo.Delete(txn, cancellationToken);
        return Results.NoContent();
    }

    private static PortfolioPositionResponse BuildPositionResponse(
        string symbol, string stockName, int stockId,
        decimal netShares, decimal avgBuyPrice,
        decimal totalCostUsd, decimal? costEur,
        StockPrice? latestPrice, IReadOnlyList<StockPrice> recentPrices,
        decimal eurRate, int transactionCount)
    {
        var currentValueUsd = latestPrice is not null && netShares > 0 ? netShares * latestPrice.Close : (decimal?)null;
        var currentValueEur = currentValueUsd.HasValue ? currentValueUsd.Value * eurRate : (decimal?)null;
        var gainUsd = currentValueUsd.HasValue ? currentValueUsd.Value - netShares * avgBuyPrice : (decimal?)null;
        var costBase = netShares * avgBuyPrice;
        var gainUsdPct = gainUsd.HasValue && costBase > 0 ? gainUsd.Value / costBase * 100m : (decimal?)null;
        var gainEur = (currentValueEur.HasValue && costEur.HasValue) ? currentValueEur.Value - costEur.Value : (decimal?)null;
        var gainEurPct = gainEur.HasValue && costEur is > 0 ? gainEur.Value / costEur.Value * 100m : (decimal?)null;
        var fxContribution = (gainEur.HasValue && gainUsd.HasValue) ? gainEur.Value - gainUsd.Value * eurRate : (decimal?)null;

        decimal? trend7dPct = null;
        decimal? trend30dPct = null;
        if (recentPrices.Count >= 7 && recentPrices[6].Close > 0)
            trend7dPct = (recentPrices[0].Close - recentPrices[6].Close) / recentPrices[6].Close * 100m;
        if (recentPrices.Count >= 30 && recentPrices[29].Close > 0)
            trend30dPct = (recentPrices[0].Close - recentPrices[29].Close) / recentPrices[29].Close * 100m;

        return new PortfolioPositionResponse(
            symbol, stockName, stockId,
            netShares, avgBuyPrice,
            totalCostUsd, costEur,
            latestPrice?.Close, latestPrice?.Date,
            currentValueUsd, currentValueEur,
            gainUsd, gainUsdPct,
            gainEur, gainEurPct,
            fxContribution,
            trend7dPct, trend30dPct,
            transactionCount);
    }
}
