using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncZacksBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

internal sealed class SyncZacksBySymbolHandler(IZacksSnapshotImportService ImportService)
    : IRequestHandler<SyncZacksBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncZacksBySymbolCommand request, CancellationToken cancellationToken) =>
        ImportService.Sync(request.Symbol, cancellationToken);
}
