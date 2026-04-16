using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetStockAnalysisBySymbolQuery(string Symbol, DateOnly? ReferenceDate)
    : IRequest<StockDetailResult?>;

internal sealed class GetStockAnalysisBySymbolHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetStockAnalysisBySymbolQuery, StockDetailResult?>
{
    public Task<StockDetailResult?> Handle(
        GetStockAnalysisBySymbolQuery request,
        CancellationToken cancellationToken) =>
        AnalysisService.GetStockAnalysis(request.Symbol, request.ReferenceDate, cancellationToken);
}
