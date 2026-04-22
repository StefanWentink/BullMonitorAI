using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetMomentumWatchQuery(int TopN)
    : IRequest<List<MomentumWatchEntry>>;

public sealed class GetMomentumWatchHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetMomentumWatchQuery, List<MomentumWatchEntry>>
{
    public Task<List<MomentumWatchEntry>> Handle(
        GetMomentumWatchQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetMomentumWatch(request.TopN, cancellationToken);
}
