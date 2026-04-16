using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using MediatR;

namespace BullMonitor.Application.Queries.Analysis;

public record GetRisersQuery(DateOnly? ReferenceDate, int LookbackDays, int TopN)
    : IRequest<List<StockRiserResult>>;

internal sealed class GetRisersHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetRisersQuery, List<StockRiserResult>>
{
    public Task<List<StockRiserResult>> Handle(
        GetRisersQuery request,
        CancellationToken cancellationToken) =>
        AnalysisService.GetRisers(request.ReferenceDate, request.LookbackDays, request.TopN, cancellationToken);
}
