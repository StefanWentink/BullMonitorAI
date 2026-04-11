using BullMonitor.Api.Contracts;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Api.Endpoints;

internal static class PortfolioEndpoints
{
    internal static void MapPortfolioEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/portfolio");

        group.MapPost("/{symbol}", RegisterTransactionAsync)
            .WithName("RegisterTransaction")
            .WithSummary("Register a buy (positive quantity) or sell (negative quantity) transaction. To correct a mistake add a reversing entry.");

        group.MapGet("/{symbol}", GetPortfolioBySymbolAsync)
            .WithName("GetPortfolioBySymbol")
            .WithSummary("Get all transactions and current position P&L for a single stock.");

        group.MapGet("/", GetPortfolioSummaryAsync)
            .WithName("GetPortfolioSummary")
            .WithSummary("Get portfolio summary with unrealized P&L per position, sorted by total cost.");

        group.MapDelete("/{id:long}", DeleteTransactionAsync)
            .WithName("DeleteTransaction")
            .WithSummary("Remove a transaction by id.");

        group.MapPost("/by-id/{stockId:int}", RegisterTransactionByIdAsync)
            .WithName("RegisterTransactionById")
            .WithSummary("Register a buy or sell transaction using the stock's integer ID.");

        group.MapGet("/by-id/{stockId:int}", GetPortfolioByIdAsync)
            .WithName("GetPortfolioById")
            .WithSummary("Get all transactions and current position P&L for a stock by its integer ID.");
    }

    private static async Task<IResult> RegisterTransactionAsync(
        string symbol,
        RegisterTransactionRequest req,
        IEntityQueryService<Stock> stockQuery,
        IEntityRepositoryService<StockTransaction> transactionRepo,
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery
            .Single(
                s => s.Symbol == symbol.ToUpperInvariant(),
                cancellationToken);

        if (stock is null)
            return Results.NotFound(new { error = $"Stock '{symbol}' not found" });

        if (req.Quantity == 0)
            return Results.BadRequest(new { error = "Quantity must not be zero. Use positive for buy, negative for sell." });

        if (req.PricePerShare <= 0)
            return Results.BadRequest(new { error = "PricePerShare must be greater than zero." });

        var entity = new StockTransaction
        {
            StockId = stock.Id,
            Quantity = req.Quantity,
            PricePerShare = req.PricePerShare,
            TransactionDate = (req.TransactionDate ?? DateTime.UtcNow).ToUniversalTime(),
            UsdEurRate = req.UsdEurRate,
            Note = req.Note,
        };

        var created = await transactionRepo.Insert(entity, cancellationToken);
        var totalUsd = created.Quantity * created.PricePerShare;
        var totalEur = created.UsdEurRate.HasValue ? totalUsd * created.UsdEurRate.Value : (decimal?)null;

        return Results.Created($"/api/portfolio/{symbol}", new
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

    private static async Task<IResult> GetPortfolioBySymbolAsync(
        string symbol,
        IEntityQueryService<Stock> stockQuery,
        IEntityQueryService<StockTransaction> transactionQuery,
        IStockPriceService priceService,
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery
            .Single(
                s => s.Symbol == symbol.ToUpperInvariant(),
                cancellationToken);

        if (stock is null)
            return Results.NotFound(new { error = $"Stock '{symbol}' not found" });

        var txns = await transactionQuery.Get(
            t => t.StockId == stock.Id,
            t => new
            {
                t.Id,
                t.Quantity,
                t.PricePerShare,
                t.TransactionDate,
                t.UsdEurRate,
                t.Note,
                t.CreatedAt,
                Side = t.Quantity > 0 ? "Buy" : "Sell",
                TotalValueUsd = t.Quantity * t.PricePerShare,
            },
            cancellationToken);

        var netShares = txns.Sum(t => t.Quantity);
        var buys = txns.Where(t => t.Quantity > 0).ToList();
        var totalBuyQty = buys.Sum(t => t.Quantity);
        var totalBuyCost = buys.Sum(t => t.TotalValueUsd);
        var avgBuyPrice = totalBuyQty > 0 ? totalBuyCost / totalBuyQty : 0m;

        var latestPrice = await priceService.GetLatestForStock(stock.Id, cancellationToken);
        var currentValue = latestPrice is not null && netShares > 0 ? netShares * latestPrice.Close : (decimal?)null;
        var unrealizedPnl = currentValue.HasValue ? currentValue.Value - netShares * avgBuyPrice : (decimal?)null;

        return Results.Ok(new
        {
            Symbol = stock.Symbol,
            stock.Name,
            Position = new
            {
                NetShares = netShares,
                AvgBuyPrice = avgBuyPrice,
                TotalCostUsd = totalBuyCost,
                LatestPriceUsd = latestPrice?.Close,
                LatestPriceDate = latestPrice is not null ? DateOnly.FromDateTime(latestPrice.Date) : (DateOnly?)null,
                CurrentValueUsd = currentValue,
                UnrealizedPnlUsd = unrealizedPnl,
                UnrealizedPnlPct = currentValue.HasValue && totalBuyCost > 0 ? unrealizedPnl!.Value / totalBuyCost * 100m : (decimal?)null,
            },
            Transactions = txns.OrderByDescending(t => t.TransactionDate),
        });
    }

    private static async Task<IResult> GetPortfolioSummaryAsync(
        IEntityQueryService<StockTransaction> transactionQuery,
        IStockPriceService priceService,
        CancellationToken cancellationToken)
    {
        var allTxns = await transactionQuery.Get(
            null,
            t => new
            {
                t.StockId,
                Symbol = t.Stock.Symbol,
                StockName = t.Stock.Name,
                t.Quantity,
                t.PricePerShare,
                t.TransactionDate,
                t.UsdEurRate,
            },
            cancellationToken);

        if (allTxns.Count == 0)
            return Results.Ok(new { totalCostUsd = 0m, totalCurrentValueUsd = (decimal?)null, positions = Array.Empty<object>() });

        var grouped = allTxns
            .GroupBy(t => new { t.StockId, t.Symbol, t.StockName })
            .Select(g =>
            {
                var buys = g.Where(t => t.Quantity > 0).ToList();
                var netShares = g.Sum(t => t.Quantity);
                var totalBuyQty = buys.Sum(t => t.Quantity);
                var totalCost = buys.Sum(t => t.Quantity * t.PricePerShare);
                var avgBuyPrice = totalBuyQty > 0 ? totalCost / totalBuyQty : 0m;
                return new
                {
                    g.Key.StockId,
                    g.Key.Symbol,
                    g.Key.StockName,
                    NetShares = netShares,
                    TotalBuyShares = totalBuyQty,
                    TotalSellShares = Math.Abs(g.Where(t => t.Quantity < 0).Sum(t => t.Quantity)),
                    AvgBuyPrice = avgBuyPrice,
                    TotalCostUsd = totalCost,
                    TransactionCount = g.Count(),
                };
            })
            .OrderByDescending(p => p.TotalCostUsd)
            .ToList();

        var positions = new List<object>();
        foreach (var pos in grouped)
        {
            var latest = pos.NetShares != 0
                ? await priceService.GetLatestForStock(pos.StockId, cancellationToken)
                : null;
            var currentValue = latest is not null && pos.NetShares > 0 ? pos.NetShares * latest.Close : (decimal?)null;
            var unrealizedPnl = currentValue.HasValue ? currentValue.Value - pos.NetShares * pos.AvgBuyPrice : (decimal?)null;

            positions.Add(new
            {
                pos.Symbol,
                pos.StockName,
                pos.NetShares,
                pos.TotalBuyShares,
                pos.TotalSellShares,
                pos.AvgBuyPrice,
                pos.TotalCostUsd,
                LatestPriceUsd = latest?.Close,
                LatestPriceDate = latest is not null ? DateOnly.FromDateTime(latest.Date) : (DateOnly?)null,
                CurrentValueUsd = currentValue,
                UnrealizedPnlUsd = unrealizedPnl,
                UnrealizedPnlPct = currentValue.HasValue && pos.TotalCostUsd > 0
                    ? unrealizedPnl!.Value / pos.TotalCostUsd * 100m : (decimal?)null,
                pos.TransactionCount,
            });
        }

        return Results.Ok(new
        {
            TotalCostUsd = grouped.Sum(p => p.TotalCostUsd),
            TotalCurrentValueUsd = (decimal?)null,
            Positions = positions,
        });
    }

    private static async Task<IResult> RegisterTransactionByIdAsync(
        int stockId,
        RegisterTransactionRequest req,
        IEntityQueryService<Stock> stockQuery,
        IEntityRepositoryService<StockTransaction> transactionRepo,
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery.Single(s => s.Id == stockId, cancellationToken);

        if (stock is null)
            return Results.NotFound(new { error = $"Stock with id '{stockId}' not found" });

        if (req.Quantity == 0)
            return Results.BadRequest(new { error = "Quantity must not be zero. Use positive for buy, negative for sell." });

        if (req.PricePerShare <= 0)
            return Results.BadRequest(new { error = "PricePerShare must be greater than zero." });

        var entity = new StockTransaction
        {
            StockId = stock.Id,
            Quantity = req.Quantity,
            PricePerShare = req.PricePerShare,
            TransactionDate = (req.TransactionDate ?? DateTime.UtcNow).ToUniversalTime(),
            UsdEurRate = req.UsdEurRate,
            Note = req.Note,
        };

        var created = await transactionRepo.Insert(entity, cancellationToken);
        var totalUsd = created.Quantity * created.PricePerShare;
        var totalEur = created.UsdEurRate.HasValue ? totalUsd * created.UsdEurRate.Value : (decimal?)null;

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
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery.Single(s => s.Id == stockId, cancellationToken);

        if (stock is null)
            return Results.NotFound(new { error = $"Stock with id '{stockId}' not found" });

        var txns = await transactionQuery.Get(
            t => t.StockId == stock.Id,
            t => new
            {
                t.Id,
                t.Quantity,
                t.PricePerShare,
                t.TransactionDate,
                t.UsdEurRate,
                t.Note,
                t.CreatedAt,
                Side = t.Quantity > 0 ? "Buy" : "Sell",
                TotalValueUsd = t.Quantity * t.PricePerShare,
            },
            cancellationToken);

        var netShares = txns.Sum(t => t.Quantity);
        var buys = txns.Where(t => t.Quantity > 0).ToList();
        var totalBuyQty = buys.Sum(t => t.Quantity);
        var totalBuyCost = buys.Sum(t => t.TotalValueUsd);
        var avgBuyPrice = totalBuyQty > 0 ? totalBuyCost / totalBuyQty : 0m;

        var latestPrice = await priceService.GetLatestForStock(stock.Id, cancellationToken);
        var currentValue = latestPrice is not null && netShares > 0 ? netShares * latestPrice.Close : (decimal?)null;
        var unrealizedPnl = currentValue.HasValue ? currentValue.Value - netShares * avgBuyPrice : (decimal?)null;

        return Results.Ok(new
        {
            Symbol = stock.Symbol,
            stock.Name,
            Position = new
            {
                NetShares = netShares,
                AvgBuyPrice = avgBuyPrice,
                TotalCostUsd = totalBuyCost,
                LatestPriceUsd = latestPrice?.Close,
                LatestPriceDate = latestPrice is not null ? DateOnly.FromDateTime(latestPrice.Date) : (DateOnly?)null,
                CurrentValueUsd = currentValue,
                UnrealizedPnlUsd = unrealizedPnl,
                UnrealizedPnlPct = currentValue.HasValue && totalBuyCost > 0 ? unrealizedPnl!.Value / totalBuyCost * 100m : (decimal?)null,
            },
            Transactions = txns.OrderByDescending(t => t.TransactionDate),
        });
    }

    private static async Task<IResult> DeleteTransactionAsync(
        long id,
        IEntityQueryService<StockTransaction> transactionQuery,
        IEntityRepositoryService<StockTransaction> transactionRepo,
        CancellationToken cancellationToken)
    {
        var txn = await transactionQuery.Single(t => t.Id == id, cancellationToken);
        if (txn is null) return Results.NotFound(new { error = $"Transaction {id} not found" });
        await transactionRepo.Delete(txn, cancellationToken);
        return Results.NoContent();
    }
}
