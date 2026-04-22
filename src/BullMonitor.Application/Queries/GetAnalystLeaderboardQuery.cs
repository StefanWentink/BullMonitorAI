using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetAnalystLeaderboardQuery(int TopN)
    : IRequest<List<AnalystLeaderboardEntry>>;

public sealed class GetAnalystLeaderboardHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetAnalystLeaderboardQuery, List<AnalystLeaderboardEntry>>
{
    public Task<List<AnalystLeaderboardEntry>> Handle(
        GetAnalystLeaderboardQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetAnalystLeaderboard(request.TopN, cancellationToken);
}
