using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetMlLeaderboardQuery(int TopN)
    : IRequest<List<MlLeaderboardEntry>>;

public sealed class GetMlLeaderboardHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetMlLeaderboardQuery, List<MlLeaderboardEntry>>
{
    public Task<List<MlLeaderboardEntry>> Handle(
        GetMlLeaderboardQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetMlLeaderboard(request.TopN, cancellationToken);
}
