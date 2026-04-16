using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncFinraCommand : IRequest<StockImportResult>;

internal sealed class SyncFinraHandler(IFinraShortInterestImportService ImportService)
    : IRequestHandler<SyncFinraCommand, StockImportResult>
{
    public Task<StockImportResult> Handle(SyncFinraCommand request, CancellationToken cancellationToken) =>
        ImportService.SyncAll(cancellationToken);
}
