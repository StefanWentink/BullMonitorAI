using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncFinraThresholdCommand : IRequest<StockImportResult>;

internal sealed class SyncFinraThresholdHandler(IFinraThresholdListImportService ImportService)
    : IRequestHandler<SyncFinraThresholdCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinraThresholdCommand request, CancellationToken cancellationToken) =>
        ImportService.SyncAll(cancellationToken);
}
