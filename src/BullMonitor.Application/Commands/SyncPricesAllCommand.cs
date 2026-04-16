using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncPricesAllCommand : IRequest<StockImportResult>;

internal sealed class SyncPricesAllHandler(IPriceImportService ImportService)
    : IRequestHandler<SyncPricesAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncPricesAllCommand request, CancellationToken cancellationToken) =>
        ImportService.UpdateAllLatestPrices(cancellationToken);
}
