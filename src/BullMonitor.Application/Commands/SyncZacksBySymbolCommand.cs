using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncZacksBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

public sealed class SyncZacksBySymbolHandler(IZacksSnapshotImportService ImportService)
    : IRequestHandler<SyncZacksBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncZacksBySymbolCommand request, CancellationToken cancellationToken)
        => ImportService.Sync(request.Symbol, cancellationToken);
}
