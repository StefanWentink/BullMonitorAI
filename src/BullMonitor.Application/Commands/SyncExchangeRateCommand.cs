using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Services.Stock.Interfaces;

namespace BullMonitor.Application.Commands;

public sealed record SyncExchangeRateCommand : IRequest<ExchangeRateHistory?>;

public sealed class SyncExchangeRateHandler(IExchangeRateImportService ImportService)
    : IRequestHandler<SyncExchangeRateCommand, ExchangeRateHistory?>
{
    public Task<ExchangeRateHistory?> Handle(SyncExchangeRateCommand request, CancellationToken cancellationToken)
        => ImportService.SyncTodayAsync(cancellationToken);
}
