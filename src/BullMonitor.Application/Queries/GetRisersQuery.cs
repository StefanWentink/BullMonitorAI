using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetRisersQuery(DateOnly? ReferenceDate, int Days, int TopN)
    : IRequest<List<StockRiserResult>>;

public sealed class GetRisersHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetRisersQuery, List<StockRiserResult>>
{
    public Task<List<StockRiserResult>> Handle(
        GetRisersQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetRisers(request.ReferenceDate, request.Days, request.TopN, cancellationToken);
}
