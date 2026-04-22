using BullMonitor.Services.Stock.Interfaces;

namespace BullMonitor.Application.Commands;

public sealed record SyncMacroCommand : IRequest;

public sealed class SyncMacroHandler(IMacroImportService ImportService)
    : IRequestHandler<SyncMacroCommand>
{
    public async Task<Unit> Handle(SyncMacroCommand request, CancellationToken cancellationToken)
    {
        await ImportService.SyncAsync(cancellationToken);
        return Unit.Value;
    }
}
