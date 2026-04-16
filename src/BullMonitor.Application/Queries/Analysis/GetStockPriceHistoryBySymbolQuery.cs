using BullMonitor.Application.Models;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetStockPriceHistoryBySymbolQuery(string Symbol, int Days)
    : IRequest<List<StockPricePoint>>;

internal sealed class GetStockPriceHistoryBySymbolHandler(IEntityQuery<StockPrice> PriceQuery)
    : IRequestHandler<GetStockPriceHistoryBySymbolQuery, List<StockPricePoint>>
{
    public async Task<List<StockPricePoint>> Handle(
        GetStockPriceHistoryBySymbolQuery request,
        CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.Today).AddDays(-request.Days);
        return await PriceQuery.Get(
            p => p.Stock.Symbol == request.Symbol && p.Date >= cutoff,
            p => new StockPricePoint(p.Date, p.Open, p.High, p.Low, p.Close, p.Volume),
            cancellationToken);
    }
}
