using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncFinvizAllCommand : IRequest<StockImportResult>;

public sealed class SyncFinvizAllHandler(IFinvizSnapshotImportService ImportService)
    : IRequestHandler<SyncFinvizAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinvizAllCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAll(cancellationToken);
}
