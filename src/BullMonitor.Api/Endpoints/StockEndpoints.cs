using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Api.Contracts;

namespace BullMonitor.Api.Endpoints;

internal static class StockEndpoints
{
    internal static void MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/stocks");

        group.MapGet("/", GetStocksAsync)
            .WithName("GetStocks")
            .WithSummary("Get first 50 stocks.");

        group.MapGet("/{symbol}", GetStockBySymbolAsync)
            .WithName("GetStockBySymbol")
            .WithSummary("Get stock details by symbol.");

        group.MapGet("/by-id/{id:int}", GetStockByIdAsync)
            .WithName("GetStockById")
            .WithSummary("Get stock details by integer ID.");

        group.MapGet("/by-sector/{sectorName}", GetStocksBySectorAsync)
            .WithName("GetStocksBySector")
            .WithSummary("Get stocks by sector.");

        group.MapPatch("/{symbol}/industry", UpdateStockIndustryBySymbolAsync)
            .WithName("UpdateStockIndustryBySymbol")
            .WithSummary("Set the industry for a stock by symbol.");

        group.MapPatch("/by-id/{id:int}/industry", UpdateStockIndustryByIdAsync)
            .WithName("UpdateStockIndustryById")
            .WithSummary("Set the industry for a stock by integer ID.");
    }

    private static async Task<IResult> GetStocksAsync(
        IEntityQuery<Stock> stockQuery,
        CancellationToken cancellationToken)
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
    }

    private static async Task<IResult> GetStockBySymbolAsync(
        string symbol,
        IEntityQuery<Stock> stockQuery,
        CancellationToken cancellationToken)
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
    }

    private static async Task<IResult> GetStockByIdAsync(
        int id,
        IEntityQuery<Stock> stockQuery,
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery.Single(
            s => s.Id == id,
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
            : Results.NotFound(new { error = $"Stock with id {id} not found" });
    }

    private static async Task<IResult> GetStocksBySectorAsync(
        string sectorName,
        IEntityQuery<Stock> stockQuery,
        CancellationToken cancellationToken)
    {
        var stocks = await stockQuery.Get(
            s => s.Industry.Sector.Name == sectorName,
            cancellationToken);
        return Results.Ok(stocks.Select(s => new { s.Symbol, s.Name }));
    }

    private static async Task<IResult> UpdateStockIndustryBySymbolAsync(
        string symbol,
        UpdateIndustryRequest req,
        IEntityQuery<Stock> stockQuery,
        IEntityRepository<Stock> stockRepo,
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery.Single(s => s.Symbol == symbol, cancellationToken);
        if (stock is null) return Results.NotFound(new { error = $"Stock '{symbol}' not found" });
        stock.IndustryId = req.IndustryId;
        stock.UpdatedAt = DateTime.UtcNow;
        await stockRepo.Update(stock, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> UpdateStockIndustryByIdAsync(
        int id,
        UpdateIndustryRequest req,
        IEntityQuery<Stock> stockQuery,
        IEntityRepository<Stock> stockRepo,
        CancellationToken cancellationToken)
    {
        var stock = await stockQuery.Single(s => s.Id == id, cancellationToken);
        if (stock is null) return Results.NotFound(new { error = $"Stock with id {id} not found" });
        stock.IndustryId = req.IndustryId;
        stock.UpdatedAt = DateTime.UtcNow;
        await stockRepo.Update(stock, cancellationToken);
        return Results.NoContent();
    }
}
