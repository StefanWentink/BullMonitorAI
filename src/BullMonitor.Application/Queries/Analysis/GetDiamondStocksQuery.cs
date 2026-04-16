using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetDiamondStocksQuery(DateOnly? ReferenceDate) : IRequest<List<StockSummaryResult>>;

internal sealed class GetDiamondStocksHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetDiamondStocksQuery, List<StockSummaryResult>>
{
    public async Task<List<StockSummaryResult>> Handle(
        GetDiamondStocksQuery request,
        CancellationToken cancellationToken)
    {
        var results = await AnalysisService.GetRankedStocks(request.ReferenceDate, cancellationToken);
        return results
            .Where(r => r.Scores.InvestmentProfile.IsDiamond)
            .OrderByDescending(r => r.Scores.CatalystScore ?? r.Scores.OverallScore ?? -1)
            .ThenByDescending(r => r.Scores.OverallScore ?? -1)
            .ToList();
    }
}
