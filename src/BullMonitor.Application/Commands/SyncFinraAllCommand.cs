using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncFinraAllCommand : IRequest<StockImportResult>;

public sealed class SyncFinraAllHandler(IFinraShortImportService ImportService)
    : IRequestHandler<SyncFinraAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinraAllCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAll(cancellationToken);
}
