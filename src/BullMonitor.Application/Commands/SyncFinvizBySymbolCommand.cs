using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncFinvizBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

public sealed class SyncFinvizBySymbolHandler(IFinvizSnapshotImportService ImportService)
    : IRequestHandler<SyncFinvizBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinvizBySymbolCommand request, CancellationToken cancellationToken)
        => ImportService.Sync(request.Symbol, cancellationToken);
}
