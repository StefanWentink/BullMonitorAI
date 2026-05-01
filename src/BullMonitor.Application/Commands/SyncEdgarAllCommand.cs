using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncEdgarAllCommand : IRequest<StockImportResult>;

public sealed class SyncEdgarAllHandler(IEdgarFundamentalsImportService ImportService)
    : IRequestHandler<SyncEdgarAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncEdgarAllCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAll(cancellationToken);
}
