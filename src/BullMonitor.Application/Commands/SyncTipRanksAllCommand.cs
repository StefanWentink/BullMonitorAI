using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncTipRanksAllCommand : IRequest<StockImportResult>;

internal sealed class SyncTipRanksAllHandler(ITipRanksRatingImportService ImportService)
    : IRequestHandler<SyncTipRanksAllCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncTipRanksAllCommand request, CancellationToken cancellationToken) =>
        ImportService.SyncAll(cancellationToken);
}
