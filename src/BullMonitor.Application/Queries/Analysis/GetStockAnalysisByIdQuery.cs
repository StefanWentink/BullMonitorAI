using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetStockAnalysisByIdQuery(int StockId, DateOnly? ReferenceDate)
    : IRequest<StockDetailResult?>;

internal sealed class GetStockAnalysisByIdHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetStockAnalysisByIdQuery, StockDetailResult?>
{
    public Task<StockDetailResult?> Handle(
        GetStockAnalysisByIdQuery request,
        CancellationToken cancellationToken) =>
        AnalysisService.GetStockAnalysis(request.StockId, request.ReferenceDate, cancellationToken);
}
