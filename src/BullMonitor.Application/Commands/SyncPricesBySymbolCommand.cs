using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncPricesBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

internal sealed class SyncPricesBySymbolHandler(IPriceImportService ImportService)
    : IRequestHandler<SyncPricesBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncPricesBySymbolCommand request, CancellationToken cancellationToken) =>
        ImportService.UpdateLatestPrice(request.Symbol, cancellationToken);
}
