using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncFinraThresholdCommand : IRequest<StockImportResult>;

public sealed class SyncFinraThresholdHandler(IFinraThresholdListImportService ImportService)
    : IRequestHandler<SyncFinraThresholdCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinraThresholdCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAll(cancellationToken);
}
