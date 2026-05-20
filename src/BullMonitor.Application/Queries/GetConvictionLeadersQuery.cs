using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetConvictionLeadersQuery(int TopN = 25) : IRequest<List<ConvictionLeaderEntry>>;

public sealed class GetConvictionLeadersHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetConvictionLeadersQuery, List<ConvictionLeaderEntry>>
{
    public Task<List<ConvictionLeaderEntry>> Handle(
        GetConvictionLeadersQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetConvictionLeaders(request.TopN, cancellationToken);
}
