using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetRankedStocksSinceQuery(DateOnly ReferenceDate)
    : IRequest<List<StockSummaryResult>>;

public sealed class GetRankedStocksSinceHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetRankedStocksSinceQuery, List<StockSummaryResult>>
{
    public Task<List<StockSummaryResult>> Handle(
        GetRankedStocksSinceQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetRankedStocksSince(request.ReferenceDate, cancellationToken);
}
