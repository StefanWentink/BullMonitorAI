using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Application.Queries;

public sealed record GetConvictionPickQuery : IRequest<ConvictionPickResult?>;

public sealed class GetConvictionPickHandler(IStockAnalysisService AnalysisService)
    : IRequestHandler<GetConvictionPickQuery, ConvictionPickResult?>
{
    public Task<ConvictionPickResult?> Handle(
        GetConvictionPickQuery request,
        CancellationToken cancellationToken)
        => AnalysisService.GetConvictionPick(cancellationToken);
}
