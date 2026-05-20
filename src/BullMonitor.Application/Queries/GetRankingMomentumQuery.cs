using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetRankingMomentumQuery(int TopN)
    : IRequest<List<RankingMomentumEntry>>;

public sealed class GetRankingMomentumHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetRankingMomentumQuery, List<RankingMomentumEntry>>
{
    public Task<List<RankingMomentumEntry>> Handle(
        GetRankingMomentumQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetRankingMomentum(request.TopN, cancellationToken);
}
