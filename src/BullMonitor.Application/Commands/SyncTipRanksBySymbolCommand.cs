using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Application.Commands;

public sealed record SyncTipRanksBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

public sealed class SyncTipRanksBySymbolHandler(ITipRanksRatingImportService ImportService)
    : IRequestHandler<SyncTipRanksBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncTipRanksBySymbolCommand request, CancellationToken cancellationToken)
        => ImportService.Sync(request.Symbol, cancellationToken);
}
