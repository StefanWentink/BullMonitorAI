using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Services.Stock.Services;
using BullMonitor.Data.EF.Extensions;
using BullMonitor.Data.Seeding.Extensions;
using BullMonitor.Mine.FinancialModelingPrep;
using BullMonitor.Mine.TipRanks;
using BullMonitor.Mine.YahooFinance;
using BullMonitor.Mine.Zacks;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Scalar.AspNetCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddYahooFinanceProviders(builder.Configuration);
builder.Services.AddFinancialModelingPrepProviders(builder.Configuration);
builder.Services.AddZacksProviders(builder.Configuration);
builder.Services.AddTipRanksProviders(builder.Configuration);
builder.Services.AddStockServices();

builder
    .Services
    .AddBullMonitorDbContext(builder.Configuration)
    .AddDataContext(builder.Configuration)
    .AddDatabaseSeeding(builder.Configuration)
    .AddStockAnalysis(builder.Configuration)
    .AddOpenApi();

// EF navigation properties create cycles (e.g. ZacksRating → Stock → ZacksRatings).
// IgnoreCycles writes null at the point of a back-reference instead of recursing infinitely.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200")
     .AllowAnyHeader()
     .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors();

var stocksApi = app.MapGroup("/api/stocks");

var analysisApi = app.MapGroup("/api/analysis");

var refsApi = app.MapGroup("/api/refs");

analysisApi.MapGet("/", async (
    DateOnly? referenceDate,
    int page,
    int pageSize,
    IStockAnalysisService analysisService,
    CancellationToken cancellationToken) =>
{
    var pageNum  = Math.Max(1, page == 0 ? 1 : page);
    var size     = Math.Clamp(pageSize == 0 ? 50 : pageSize, 1, 500);
    var results  = await analysisService.GetRankedStocks(referenceDate, cancellationToken);
    var total    = results.Count;
    var items    = results
        .Skip((pageNum - 1) * size)
        .Take(size)
        .Select(r => new
        {
            r.Symbol,
            r.Name,
            r.Sector,
            r.Exchange,
            r.CurrentPrice,
            r.ZacksRank,
            r.SmartScore,
            r.DividendYield,
            r.AnalystPriceTarget,
            r.AnalystCount,
            r.AnalystUpsidePercent,
            r.ZacksDataDate,
            r.TipRanksDataDate,
            r.PriceDataDate,
            r.Scores,
        });
    return Results.Ok(new { total, page = pageNum, pageSize = size, items });
})
.WithName("GetRankedStocks")
.WithSummary("Get all active stocks ranked by OverallScore. Scores are computed on-the-fly from the latest available provider data.");

analysisApi.MapGet("/{symbol}", async (
    string symbol,
    DateOnly? referenceDate,
    IStockAnalysisService analysisService,
    CancellationToken cancellationToken) =>
{
    var result = await analysisService.GetStockAnalysis(symbol, referenceDate, cancellationToken);
    return result is null
        ? Results.NotFound(new { error = $"Stock '{symbol}' not found or inactive" })
        : Results.Ok(result);
})
.WithName("GetStockAnalysis")
.WithSummary("Get the full analysis for a single stock, including all raw provider snapshots and computed scores.");

analysisApi.MapGet("/{symbol}/prices", async (
    string symbol,
    int? days,
    IEntityQuery<StockPrice> priceQuery,
    CancellationToken cancellationToken) =>
{
    var cutoff = DateTime.UtcNow.AddDays(-(days ?? 90));
    var prices = await priceQuery.Get(
        p => p.Stock.Symbol == symbol && p.Date >= cutoff,
        p => new { Date = DateOnly.FromDateTime(p.Date), p.Open, p.High, p.Low, p.Close, p.Volume },
        cancellationToken);
    return prices.Count == 0
        ? Results.NotFound(new { error = $"No price data found for '{symbol}'" })
        : Results.Ok(prices.OrderBy(p => p.Date));
})
.WithName("GetStockPriceHistory")
.WithSummary("Get historical OHLC price data for a stock. Days defaults to 90.");

stocksApi.MapGet("/", async (IEntityQuery<Stock> stockQuery, CancellationToken cancellationToken) =>
{
    var stocks = await stockQuery.Get(
        null,
        s => new
        {
            s.Symbol,
            s.Name,
            Exchange = s.StockMarket.Code,
            Sector = s.Industry.Sector.Name
        },
        cancellationToken);

    return Results.Ok(stocks.Take(50));
})
.WithName("GetStocks")
.WithSummary("Get first 50 stocks");

stocksApi.MapGet("/{symbol}", async (
    string symbol,
    IEntityQuery<Stock> stockQuery,
    CancellationToken cancellationToken) =>
{
    var stock = await stockQuery.Single(
        s => s.Symbol == symbol,
        s => new
        {
            s.Symbol,
            s.Name,
            Exchange = s.StockMarket.Code,
            Sector = s.Industry.Sector.Name,
            Industry = s.Industry.Name,
            s.Description
        },
        cancellationToken);

    return stock is not null
        ? Results.Ok(stock)
        : Results.NotFound(new { error = $"Stock '{symbol}' not found" });
})
.WithName("GetStockBySymbol")
.WithSummary("Get stock details by symbol");

stocksApi.MapGet("/by-sector/{sectorName}", async (
    string sectorName,
    IEntityQuery<Stock> stockQuery,
    CancellationToken cancellationToken) =>
{
    var stocks = await stockQuery.Get(
        s => s.Industry.Sector.Name == sectorName,
        cancellationToken);

    return Results.Ok(stocks.Select(s => new { s.Symbol, s.Name }));
})
.WithName("GetStocksBySector")
.WithSummary("Get stocks by sector");

stocksApi.MapPatch("/{symbol}/industry", async (
    string symbol,
    UpdateIndustryRequest req,
    IEntityQuery<Stock> stockQuery,
    IEntityRepository<Stock> stockRepo,
    CancellationToken cancellationToken) =>
{
    var stock = await stockQuery.Single(s => s.Symbol == symbol, cancellationToken);
    if (stock is null) return Results.NotFound(new { error = $"Stock '{symbol}' not found" });
    stock.IndustryId = req.IndustryId;
    stock.UpdatedAt = DateTime.UtcNow;
    await stockRepo.Update(stock, cancellationToken);
    return Results.NoContent();
})
.WithName("UpdateStockIndustry")
.WithSummary("Set the industry (and implicitly the sector) for a stock. Only call when the current industry is Unknown.");

refsApi.MapGet("/sectors", async (IEntityQuery<Sector> sectorQuery, CancellationToken cancellationToken) =>
{
    var sectors = await sectorQuery.Get(
        null,
        s => new { s.Id, s.Name },
        cancellationToken);
    return Results.Ok(sectors.OrderBy(s => s.Name));
})
.WithName("GetSectors")
.WithSummary("Get all sectors (id + name).");

refsApi.MapGet("/industries", async (int? sectorId, IEntityQuery<Industry> industryQuery, CancellationToken cancellationToken) =>
{
    var industries = sectorId is int sid
        ? await industryQuery.Get(i => i.SectorId == sid, i => new { i.Id, i.Name, i.SectorId }, cancellationToken)
        : await industryQuery.Get(null, i => new { i.Id, i.Name, i.SectorId }, cancellationToken);
    return Results.Ok(industries.OrderBy(i => i.Name));
})
.WithName("GetIndustries")
.WithSummary("Get industries, optionally filtered by sectorId.");

var syncApi = app.MapGroup("/api/sync");

syncApi.MapPost("/zacks", (
    IZacksSnapshotImportService importService,
    SyncProgressService progressService,
    IHostApplicationLifetime lifetime) =>
{
    _ = Task.Run(async () =>
    {
        try { await importService.SyncAll(lifetime.ApplicationStopping); }
        catch (Exception ex) { progressService.Finish("zacks", $"Error: {ex.Message}"); }
    });
    return Results.Accepted("/api/sync/progress");
})
.WithName("SyncZacksAll")
.WithSummary("Fire-and-forget: sync today's Zacks snapshot for all active stocks");

syncApi.MapPost("/zacks/{symbol}", async (
    string symbol,
    IZacksSnapshotImportService importService,
    CancellationToken cancellationToken) =>
{
    var result = await importService.Sync(symbol, cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsSkipped,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncZacksBySymbol")
.WithSummary("Sync today\'s Zacks snapshot for a specific stock symbol");

syncApi.MapPost("/tipranks", (
    ITipRanksRatingImportService importService,
    SyncProgressService progressService,
    IHostApplicationLifetime lifetime) =>
{
    _ = Task.Run(async () =>
    {
        try { await importService.SyncAll(lifetime.ApplicationStopping); }
        catch (Exception ex) { progressService.Finish("tipranks", $"Error: {ex.Message}"); }
    });
    return Results.Accepted("/api/sync/progress");
})
.WithName("SyncTipRanksAll")
.WithSummary("Fire-and-forget: sync today's TipRanks rating for all active stocks");

syncApi.MapPost("/tipranks/{symbol}", async (
    string symbol,
    ITipRanksRatingImportService importService,
    CancellationToken cancellationToken) =>
{
    var result = await importService.Sync(symbol, cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsSkipped,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncTipRanksBySymbol")
.WithSummary("Sync today\'s TipRanks rating for a specific stock symbol");

syncApi.MapPost("/prices", (
    IPriceImportService priceImportService,
    SyncProgressService progressService,
    IHostApplicationLifetime lifetime) =>
{
    _ = Task.Run(async () =>
    {
        try { await priceImportService.UpdateAllLatestPrices(lifetime.ApplicationStopping); }
        catch (Exception ex) { progressService.Finish("prices", $"Error: {ex.Message}"); }
    });
    return Results.Accepted("/api/sync/progress");
})
.WithName("SyncAllLatestPrices")
.WithSummary("Fire-and-forget: fills in any missing daily prices for all active stocks up to today (Yahoo Finance)");

syncApi.MapPost("/prices/historical", (
    DateTime? startDate,
    DateTime? endDate,
    IPriceImportService priceImportService,
    SyncProgressService progressService,
    IHostApplicationLifetime lifetime) =>
{
    _ = Task.Run(async () =>
    {
        try { await priceImportService.ImportAllHistoricalPrices(startDate, endDate, lifetime.ApplicationStopping); }
        catch (Exception ex) { progressService.Finish("historical", $"Error: {ex.Message}"); }
    });
    return Results.Accepted("/api/sync/progress");
})
.WithName("SyncAllHistoricalPrices")
.WithSummary("Fire-and-forget: import historical prices for all active stocks (defaults to last 5 years, Yahoo Finance)");

syncApi.MapPost("/prices/{symbol}", async (
    string symbol,
    IPriceImportService priceImportService,
    CancellationToken cancellationToken) =>
{
    var result = await priceImportService.UpdateLatestPrice(symbol, cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsUpdated,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncLatestPriceBySymbol")
.WithSummary("Update today\'s price for a specific stock symbol");

syncApi.MapPost("/prices/{symbol}/historical", async (
    string symbol,
    DateTime? startDate,
    DateTime? endDate,
    IPriceImportService priceImportService,
    CancellationToken cancellationToken) =>
{
    var result = await priceImportService.ImportHistoricalPrices(symbol, startDate, endDate, cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsUpdated,
            result.ItemsSkipped,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncHistoricalPricesBySymbol")
.WithSummary("Import historical prices for a specific stock symbol (defaults to last 5 years)");

syncApi.MapGet("/progress", (SyncProgressService progressService) =>
    Results.Ok(progressService.GetAll()))
.WithName("GetSyncProgress")
.WithSummary("Poll the current progress of all running (or recently completed) sync operations.");

// ── Portfolio transactions ─────────────────────────────────────────────────────

var portfolioApi = app.MapGroup("/api/portfolio");

portfolioApi.MapPost("/{symbol}", async (
    string symbol,
    RegisterTransactionRequest req,
    IEntityQueryService<Stock> stockQuery,
    IEntityRepositoryService<StockTransaction> transactionRepo,
    CancellationToken cancellationToken) =>
{
    var stock = await stockQuery.Single(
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
        Symbol = stock.Symbol,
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
})
.WithName("RegisterTransaction")
.WithSummary("Register a buy (positive quantity) or sell (negative quantity) transaction. To correct a mistake add a reversing entry.");

portfolioApi.MapGet("/{symbol}", async (
    string symbol,
    IEntityQueryService<Stock> stockQuery,
    IEntityQueryService<StockTransaction> transactionQuery,
    IStockPriceService priceService,
    CancellationToken cancellationToken) =>
{
    var stock = await stockQuery.Single(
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

    var netShares      = txns.Sum(t => t.Quantity);
    var buys           = txns.Where(t => t.Quantity > 0).ToList();
    var totalBuyQty    = buys.Sum(t => t.Quantity);
    var totalBuyCost   = buys.Sum(t => t.TotalValueUsd);
    var avgBuyPrice    = totalBuyQty > 0 ? totalBuyCost / totalBuyQty : 0m;

    var latestPrice   = await priceService.GetLatestForStock(stock.Id, cancellationToken);
    var currentValue  = latestPrice is not null && netShares > 0 ? netShares * latestPrice.Close : (decimal?)null;
    var unrealizedPnl = currentValue.HasValue ? currentValue.Value - netShares * avgBuyPrice : (decimal?)null;

    return Results.Ok(new
    {
        Symbol = stock.Symbol,
        stock.Name,
        Position = new
        {
            NetShares     = netShares,
            AvgBuyPrice   = avgBuyPrice,
            TotalCostUsd  = totalBuyCost,
            LatestPriceUsd    = latestPrice?.Close,
            LatestPriceDate   = latestPrice is not null ? DateOnly.FromDateTime(latestPrice.Date) : (DateOnly?)null,
            CurrentValueUsd   = currentValue,
            UnrealizedPnlUsd  = unrealizedPnl,
            UnrealizedPnlPct  = currentValue.HasValue && totalBuyCost > 0 ? unrealizedPnl!.Value / totalBuyCost * 100m : (decimal?)null,
        },
        Transactions = txns.OrderByDescending(t => t.TransactionDate),
    });
})
.WithName("GetPortfolioBySymbol")
.WithSummary("Get all transactions and current position P&L for a single stock.");

portfolioApi.MapGet("/", async (
    IEntityQueryService<StockTransaction> transactionQuery,
    IStockPriceService priceService,
    CancellationToken cancellationToken) =>
{
    var allTxns = await transactionQuery.Get(
        null,
        t => new
        {
            t.StockId,
            Symbol   = t.Stock.Symbol,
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
            var buys        = g.Where(t => t.Quantity > 0).ToList();
            var netShares   = g.Sum(t => t.Quantity);
            var totalBuyQty = buys.Sum(t => t.Quantity);
            var totalCost   = buys.Sum(t => t.Quantity * t.PricePerShare);
            var avgBuyPrice = totalBuyQty > 0 ? totalCost / totalBuyQty : 0m;
            return new
            {
                g.Key.StockId,
                g.Key.Symbol,
                g.Key.StockName,
                NetShares        = netShares,
                TotalBuyShares   = totalBuyQty,
                TotalSellShares  = Math.Abs(g.Where(t => t.Quantity < 0).Sum(t => t.Quantity)),
                AvgBuyPrice      = avgBuyPrice,
                TotalCostUsd     = totalCost,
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
        var currentValue  = latest is not null && pos.NetShares > 0 ? pos.NetShares * latest.Close : (decimal?)null;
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
            LatestPriceUsd   = latest?.Close,
            LatestPriceDate  = latest is not null ? DateOnly.FromDateTime(latest.Date) : (DateOnly?)null,
            CurrentValueUsd  = currentValue,
            UnrealizedPnlUsd = unrealizedPnl,
            UnrealizedPnlPct = currentValue.HasValue && pos.TotalCostUsd > 0
                ? unrealizedPnl!.Value / pos.TotalCostUsd * 100m : (decimal?)null,
            pos.TransactionCount,
        });
    }

    return Results.Ok(new
    {
        TotalCostUsd        = grouped.Sum(p => p.TotalCostUsd),
        TotalCurrentValueUsd = positions.OfType<dynamic>().Any() ? (decimal?)null : null, // enriched below if needed
        Positions = positions,
    });
})
.WithName("GetPortfolioSummary")
.WithSummary("Get portfolio summary with unrealized P&L per position, sorted by total cost.");

portfolioApi.MapDelete("/{id:long}", async (
    long id,
    IEntityQueryService<StockTransaction> transactionQuery,
    IEntityRepositoryService<StockTransaction> transactionRepo,
    CancellationToken cancellationToken) =>
{
    var txn = await transactionQuery.Single(t => t.Id == id, cancellationToken);
    if (txn is null) return Results.NotFound(new { error = $"Transaction {id} not found" });
    await transactionRepo.Delete(txn, cancellationToken);
    return Results.NoContent();
})
.WithName("DeleteTransaction")
.WithSummary("Remove a transaction by id.");

// ── Exchange rates ─────────────────────────────────────────────────────────────

var ratesApi = app.MapGroup("/api/rates");

ratesApi.MapGet("/usdeur", async (IHttpClientFactory httpFactory, CancellationToken ct) =>
{
    using var client = httpFactory.CreateClient();
    client.Timeout = TimeSpan.FromSeconds(10);
    try
    {
        var resp = await client.GetFromJsonAsync<OpenErApiResponse>(
            "https://open.er-api.com/v6/latest/USD", ct);
        if (resp?.Rates is null)
            return Results.Problem("Exchange rate service returned no data");
        _ = resp.Rates.TryGetValue("EUR", out var eur);
        return Results.Ok(new { usdToEur = eur, eurToUsd = eur > 0 ? Math.Round(1m / eur, 4) : (decimal?)null, updatedAt = resp.TimeLastUpdateUtc });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Failed to fetch exchange rate: {ex.Message}");
    }
})
.WithName("GetUsdEurRate")
.WithSummary("Get current USD/EUR exchange rate (proxied from open.er-api.com, no key required)");

app.Run();

record UpdateIndustryRequest(int IndustryId);

/// <param name="Quantity">Shares traded. Positive = buy, negative = sell.</param>
/// <param name="PricePerShare">Price per share in the stock's native currency (typically USD).</param>
/// <param name="TransactionDate">UTC date/time of the transaction. Defaults to now when omitted.</param>
/// <param name="UsdEurRate">USD-to-EUR rate at time of transaction (e.g. 0.93 means $1 = €0.93). Optional.</param>
/// <param name="Note">Optional broker reference or personal note.</param>
record RegisterTransactionRequest(
    decimal Quantity,
    decimal PricePerShare,
    DateTime? TransactionDate,
    decimal? UsdEurRate,
    string? Note
);

record OpenErApiResponse(
    [property: JsonPropertyName("base_code")] string BaseCode,
    [property: JsonPropertyName("rates")] Dictionary<string, decimal> Rates,
    [property: JsonPropertyName("time_last_update_utc")] string TimeLastUpdateUtc
);
