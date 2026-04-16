using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncTipRanksBySymbolCommand(string Symbol) : IRequest<StockImportResult>;

internal sealed class SyncTipRanksBySymbolHandler(ITipRanksRatingImportService ImportService)
    : IRequestHandler<SyncTipRanksBySymbolCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncTipRanksBySymbolCommand request, CancellationToken cancellationToken) =>
        ImportService.Sync(request.Symbol, cancellationToken);
}
