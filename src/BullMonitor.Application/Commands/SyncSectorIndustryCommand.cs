using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncSectorIndustryCommand : IRequest<StockImportResult>;

internal sealed class SyncSectorIndustryHandler(ISectorIndustrySyncService SyncService)
    : IRequestHandler<SyncSectorIndustryCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncSectorIndustryCommand request, CancellationToken cancellationToken) =>
        SyncService.SyncAsync(cancellationToken);
}
