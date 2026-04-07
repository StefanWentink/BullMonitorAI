using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Extensions;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Extensions;
using BullMonitor.Data.Analysis.Interfaces;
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

analysisApi.MapGet("/", async (
    DateOnly? referenceDate,
    IStockAnalysisService analysisService,
    CancellationToken cancellationToken) =>
{
    var results = await analysisService.GetRankedStocks(referenceDate, cancellationToken);
    return Results.Ok(results.Select(r => new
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
    }));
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

var syncApi = app.MapGroup("/api/sync");

syncApi.MapPost("/zacks", async (
    IZacksSnapshotImportService importService,
    CancellationToken cancellationToken) =>
{
    var result = await importService.SyncAll(cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsSkipped,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncZacksAll")
.WithSummary("Sync today\'s Zacks snapshot for all active stocks");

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

syncApi.MapPost("/tipranks", async (
    ITipRanksRatingImportService importService,
    CancellationToken cancellationToken) =>
{
    var result = await importService.SyncAll(cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsSkipped,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncTipRanksAll")
.WithSummary("Sync today\'s TipRanks rating for all active stocks");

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

syncApi.MapPost("/prices", async (
    IPriceImportService priceImportService,
    CancellationToken cancellationToken) =>
{
    var result = await priceImportService.UpdateAllLatestPrices(cancellationToken);
    return result.IsSuccess
        ? Results.Ok(new
        {
            result.ItemsImported,
            result.ItemsUpdated,
            DurationSeconds = result.Duration.TotalSeconds
        })
        : Results.Problem(result.ErrorMessage);
})
.WithName("SyncAllLatestPrices")
.WithSummary("Update today\'s price for all active stocks (Yahoo Finance, ~60 req/min, no daily cap)");

syncApi.MapPost("/prices/historical", async (
    DateTime? startDate,
    DateTime? endDate,
    IPriceImportService priceImportService,
    CancellationToken cancellationToken) =>
{
    var result = await priceImportService.ImportAllHistoricalPrices(startDate, endDate, cancellationToken);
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
.WithName("SyncAllHistoricalPrices")
.WithSummary("Import historical prices for all active stocks (defaults to last 5 years, Yahoo Finance)");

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

app.Run();
