using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetAnalysisStatsQuery(DateOnly? ReferenceDate) : IRequest<AnalysisStatsResult>;

internal sealed class GetAnalysisStatsHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetAnalysisStatsQuery, AnalysisStatsResult>
{
    public Task<AnalysisStatsResult> Handle(
        GetAnalysisStatsQuery request,
        CancellationToken cancellationToken) =>
        AnalysisService.GetStats(request.ReferenceDate, cancellationToken);
}
