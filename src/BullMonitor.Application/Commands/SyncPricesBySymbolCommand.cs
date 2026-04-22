using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncPricesBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

public sealed class SyncPricesBySymbolHandler(IPriceImportService ImportService)
    : IRequestHandler<SyncPricesBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncPricesBySymbolCommand request, CancellationToken cancellationToken)
        => ImportService.UpdateLatestPrice(request.Symbol, cancellationToken);
}
