using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncEdgarBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

public sealed class SyncEdgarBySymbolHandler(IEdgarFundamentalsImportService ImportService)
    : IRequestHandler<SyncEdgarBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncEdgarBySymbolCommand request, CancellationToken cancellationToken)
        => ImportService.Sync(request.Symbol, cancellationToken);
}
