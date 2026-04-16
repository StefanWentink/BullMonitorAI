using BullMonitor.Services.Stock.Interfaces;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SyncMacroCommand : IRequest<Unit>;

internal sealed class SyncMacroHandler(IMacroImportService MacroService)
    : IRequestHandler<SyncMacroCommand, Unit>
{
    public async Task<Unit> Handle(SyncMacroCommand request, CancellationToken cancellationToken)
    {
        await MacroService.SyncAsync(cancellationToken);
        return Unit.Value;
    }
}
