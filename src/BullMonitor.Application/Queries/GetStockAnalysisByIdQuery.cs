using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetStockAnalysisByIdQuery(int StockId, DateOnly? ReferenceDate)
    : IRequest<StockDetailResult?>;

public sealed class GetStockAnalysisByIdHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetStockAnalysisByIdQuery, StockDetailResult?>
{
    public Task<StockDetailResult?> Handle(
        GetStockAnalysisByIdQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetStockAnalysis(request.StockId, request.ReferenceDate, cancellationToken);
}
