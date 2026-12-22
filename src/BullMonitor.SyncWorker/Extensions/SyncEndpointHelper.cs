using BullMonitor.Application.Mediator.Interfaces;
using BullMonitor.Services.Stock.Models;
using BullMonitor.Services.Stock.Services;

namespace BullMonitor.SyncWorker.Extensions;

/// <summary>
/// Fires a long-running sync operation on a background thread and immediately returns
/// HTTP 202 Accepted.  Errors are forwarded to <see cref="SyncProgressService"/>
/// so the /api/sync/progress endpoint can surface them.
/// </summary>
internal static class SyncEndpointHelper
{
    internal static IResult AcceptAsync(
        Func<IServiceProvider, CancellationToken, Task> work,
        string progressKey,
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService)
    {
        // Begin() registers a fresh CancellationTokenSource for this key and returns its token.
        // Cancelling via DELETE /api/sync/{key}/cancel triggers that token, not the global one.
        // Import services may subsequently call Start(key, total) to record the item count —
        // that call is state-only and does NOT replace this token.
        var ct = progressService.Begin(progressKey);

        _ = Task.Run(async () =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                await work(scope.ServiceProvider, ct);
                if (!ct.IsCancellationRequested)
                    progressService.Finish(progressKey, "Completed");
            }
            catch (OperationCanceledException) { progressService.Finish(progressKey, "Cancelled"); }
            catch (Exception ex)              { progressService.Finish(progressKey, $"Error: {ex.Message}"); }
        });
        return Results.Accepted("/api/sync/progress");
    }

    internal static IResult AcceptCommand<TResponse>(
        IRequest<TResponse> command,
        string progressKey,
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService) =>
        AcceptAsync(
            async (sp, ct) =>
            {
                var result = await sp.GetRequiredService<ISender>().Send(command, ct);
                if (result is StockImportResult { IsSuccess: false } failure)
                    throw new InvalidOperationException(failure.ErrorMessage ?? "Sync failed");
            },
            progressKey, scopeFactory, progressService);
}
