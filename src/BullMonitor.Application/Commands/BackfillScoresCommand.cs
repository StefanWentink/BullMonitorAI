using BullMonitor.Data.Analysis.Interfaces;
using MediatR;

namespace BullMonitor.Application.Commands;

public record BackfillScoresCommand(DateOnly From, DateOnly? To) : IRequest<Unit>;

internal sealed class BackfillScoresHandler(IStockScoreSnapshotService SnapshotService)
    : IRequestHandler<BackfillScoresCommand, Unit>
{
    public async Task<Unit> Handle(BackfillScoresCommand request, CancellationToken cancellationToken)
    {
        await SnapshotService.BackfillAsync(request.From, request.To, cancellationToken);
        return Unit.Value;
    }
}
