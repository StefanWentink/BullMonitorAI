using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncZacksAllCommand : IRequest<StockImportResult>;

public sealed class SyncZacksAllHandler(IZacksSnapshotImportService ImportService)
    : IRequestHandler<SyncZacksAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncZacksAllCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAll(cancellationToken);
}
