using BullMonitor.Application.Models;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetStockPriceHistoryByIdQuery(int StockId, int Days)
    : IRequest<List<StockPricePoint>>;

internal sealed class GetStockPriceHistoryByIdHandler(IEntityQuery<StockPrice> PriceQuery)
    : IRequestHandler<GetStockPriceHistoryByIdQuery, List<StockPricePoint>>
{
    public async Task<List<StockPricePoint>> Handle(
        GetStockPriceHistoryByIdQuery request,
        CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.Today).AddDays(-request.Days);
        return await PriceQuery.Get(
            p => p.StockId == request.StockId && p.Date >= cutoff,
            p => new StockPricePoint(p.Date, p.Open, p.High, p.Low, p.Close, p.Volume),
            cancellationToken);
    }
}
