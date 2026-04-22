using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncPricesAllCommand : IRequest<StockImportResult>;

public sealed class SyncPricesAllHandler(IPriceImportService ImportService)
    : IRequestHandler<SyncPricesAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncPricesAllCommand request, CancellationToken cancellationToken)
        => ImportService.UpdateAllLatestPrices(cancellationToken);
}
