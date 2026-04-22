using BullMonitor.Services.Stock.Interfaces;

namespace BullMonitor.Application.Commands;

public sealed class SyncMacroHandler(IMacroImportService ImportService)
    : IRequestHandler<SyncMacroCommand>
{
    public async Task<Unit> Handle(SyncMacroCommand request, CancellationToken cancellationToken)
    {
        await ImportService.SyncAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed class SyncMacroHistoryHandler(IMacroImportService ImportService)
    : IRequestHandler<SyncMacroHistoryCommand>
{
    public async Task<Unit> Handle(SyncMacroHistoryCommand request, CancellationToken cancellationToken)
    {
        await ImportService.SyncHistoryAsync(request.Years, cancellationToken);
        return Unit.Value;
    }
}
