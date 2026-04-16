using BullMonitor.Data.Analysis.Interfaces;
using MediatR;

namespace BullMonitor.Application.Commands;

public record SnapshotScoresCommand : IRequest<Unit>;

internal sealed class SnapshotScoresHandler(IStockScoreSnapshotService SnapshotService)
    : IRequestHandler<SnapshotScoresCommand, Unit>
{
    public async Task<Unit> Handle(SnapshotScoresCommand request, CancellationToken cancellationToken)
    {
        await SnapshotService.SnapshotAsync(cancellationToken);
        return Unit.Value;
    }
}
