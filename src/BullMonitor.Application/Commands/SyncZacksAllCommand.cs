using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncZacksAllCommand : IRequest<StockImportResult>;

internal sealed class SyncZacksAllHandler(IZacksSnapshotImportService ImportService)
    : IRequestHandler<SyncZacksAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncZacksAllCommand request, CancellationToken cancellationToken) =>
        ImportService.SyncAll(cancellationToken);
}
