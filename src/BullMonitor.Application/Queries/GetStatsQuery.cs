using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetStatsQuery(DateOnly? ReferenceDate)
    : IRequest<AnalysisStatsResult>;

public sealed class GetStatsHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetStatsQuery, AnalysisStatsResult>
{
    public Task<AnalysisStatsResult> Handle(
        GetStatsQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetStats(request.ReferenceDate, cancellationToken);
}
