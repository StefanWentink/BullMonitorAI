using BullMonitor.Services.Stock.Interfaces;

namespace BullMonitor.Application.Commands;

public sealed record SyncMacroHistoryCommand(int Years) : IRequest;

public sealed class SyncMacroHistoryHandler(IMacroImportService ImportService)
    : IRequestHandler<SyncMacroHistoryCommand>
{
    public async Task<Unit> Handle(SyncMacroHistoryCommand request, CancellationToken cancellationToken)
    {
        await ImportService.SyncHistoryAsync(request.Years, cancellationToken);
        return Unit.Value;
    }
}
