using BullMonitor.Application.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetRankedStocksQuery(DateOnly? ReferenceDate, int Page, int PageSize)
    : IRequest<PagedResult<StockSummaryResult>>;

internal sealed class GetRankedStocksHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetRankedStocksQuery, PagedResult<StockSummaryResult>>
{
    public async Task<PagedResult<StockSummaryResult>> Handle(
        GetRankedStocksQuery request,
        CancellationToken cancellationToken)
    {
        var pageNum = Math.Max(1, request.Page == 0 ? 1 : request.Page);
        var size = Math.Clamp(request.PageSize == 0 ? 50 : request.PageSize, 1, 2000);
        var results = await AnalysisService.GetRankedStocks(request.ReferenceDate, cancellationToken);
        var items = results
            .Skip((pageNum - 1) * size)
            .Take(size)
            .ToList();
        return new PagedResult<StockSummaryResult>(results.Count, pageNum, size, items);
    }
}
