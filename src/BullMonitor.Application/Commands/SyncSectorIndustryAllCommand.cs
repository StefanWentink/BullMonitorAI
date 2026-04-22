using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncSectorIndustryAllCommand : IRequest<StockImportResult>;

public sealed class SyncSectorIndustryAllHandler(ISectorIndustrySyncService ImportService)
    : IRequestHandler<SyncSectorIndustryAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncSectorIndustryAllCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAsync(cancellationToken);
}
