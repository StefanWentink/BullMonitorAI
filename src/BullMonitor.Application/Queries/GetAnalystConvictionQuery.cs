using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetAnalystConvictionQuery(int TopN)
    : IRequest<List<StockAnalystConviction>>;

public sealed class GetAnalystConvictionHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetAnalystConvictionQuery, List<StockAnalystConviction>>
{
    public Task<List<StockAnalystConviction>> Handle(
        GetAnalystConvictionQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetAnalystConviction(request.TopN, cancellationToken);
}
