using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Services.Stock.Interfaces;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncExchangeRateCommand : IRequest<ExchangeRateHistory?>;

internal sealed class SyncExchangeRateHandler(IExchangeRateImportService RateService)
    : IRequestHandler<SyncExchangeRateCommand, ExchangeRateHistory?>
{
    public Task<ExchangeRateHistory?> Handle(SyncExchangeRateCommand request, CancellationToken cancellationToken) =>
        RateService.SyncTodayAsync(cancellationToken);
}
