using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetRankedStocksQuery(DateOnly? ReferenceDate)
    : IRequest<List<StockSummaryResult>>;

public sealed class GetRankedStocksHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetRankedStocksQuery, List<StockSummaryResult>>
{
    public Task<List<StockSummaryResult>> Handle(
        GetRankedStocksQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetRankedStocks(request.ReferenceDate, cancellationToken);
}
