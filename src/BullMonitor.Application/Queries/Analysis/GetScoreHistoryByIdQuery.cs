using BullMonitor.Application.Models;
using BullMonitor.Data.Abstractions.Interfaces;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetScoreHistoryByIdQuery(int StockId, int Days) : IRequest<List<ScoreHistoryPoint>>;

internal sealed class GetScoreHistoryByIdHandler(IStockScoreHistoryRepository ScoreHistoryRepo)
    : IRequestHandler<GetScoreHistoryByIdQuery, List<ScoreHistoryPoint>>
{
    public async Task<List<ScoreHistoryPoint>> Handle(
        GetScoreHistoryByIdQuery request,
        CancellationToken cancellationToken)
    {
        var history = await ScoreHistoryRepo.GetForStockAsync(request.StockId, request.Days, cancellationToken);
        return history
            .Select(h => new ScoreHistoryPoint(
                h.SnapshotDate,
                h.OverallScore,
                h.MomentumScore,
                h.FundamentalScore,
                h.GrowthScore))
            .ToList();
    }
}
