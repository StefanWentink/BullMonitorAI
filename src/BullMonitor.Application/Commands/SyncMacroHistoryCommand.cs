using BullMonitor.Services.Stock.Interfaces;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncMacroHistoryCommand(int Years) : IRequest<Unit>;

internal sealed class SyncMacroHistoryHandler(IMacroImportService MacroService)
    : IRequestHandler<SyncMacroHistoryCommand, Unit>
{
    public async Task<Unit> Handle(SyncMacroHistoryCommand request, CancellationToken cancellationToken)
    {
        await MacroService.SyncHistoryAsync(request.Years, cancellationToken);
        return Unit.Value;
    }
}
