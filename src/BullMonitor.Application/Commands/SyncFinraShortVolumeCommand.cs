using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncFinraShortVolumeCommand : IRequest<StockImportResult>;

internal sealed class SyncFinraShortVolumeHandler(IFinraShortVolumeDailyImportService ImportService)
    : IRequestHandler<SyncFinraShortVolumeCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinraShortVolumeCommand request, CancellationToken cancellationToken) =>
        ImportService.SyncAll(cancellationToken);
}
