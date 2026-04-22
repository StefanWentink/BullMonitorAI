using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncTipRanksAllCommand : IRequest<StockImportResult>;

public sealed class SyncTipRanksAllHandler(ITipRanksRatingImportService ImportService)
    : IRequestHandler<SyncTipRanksAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncTipRanksAllCommand request, CancellationToken cancellationToken)
        => ImportService.SyncAll(cancellationToken);
}
