using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetStockAnalysisBySymbolQuery(string Symbol, DateOnly? ReferenceDate)
    : IRequest<StockDetailResult?>;

public sealed class GetStockAnalysisBySymbolHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetStockAnalysisBySymbolQuery, StockDetailResult?>
{
    public Task<StockDetailResult?> Handle(
        GetStockAnalysisBySymbolQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetStockAnalysis(request.Symbol, request.ReferenceDate, cancellationToken);
}
