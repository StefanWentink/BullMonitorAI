using BullMonitor.Application.Mediator.Interfaces;
using BullMonitor.Services.Stock.Services;

namespace BullMonitor.Api.Extensions;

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
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime)
    {
        // Pre-register as running so the first progress poll sees an active state
        // and keeps polling while the background task loads its stock list.
        // Begin() also registers a per-topic CancellationTokenSource for cancel support.
        var ct = progressService.Begin(progressKey);

        _ = Task.Run(async () =>
        {
            // Link the per-topic token with ApplicationStopping inside the background task
            // so the CTS is only disposed after the work completes, not when AcceptAsync returns.
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.ApplicationStopping);
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                await work(scope.ServiceProvider, linked.Token);
                if (!linked.IsCancellationRequested)
                    progressService.Finish(progressKey, "Completed");
            }
            catch (OperationCanceledException) { progressService.Finish(progressKey, "Cancelled"); }
            catch (Exception ex) { progressService.Finish(progressKey, $"Error: {ex.Message}"); }
        });
        return Results.Accepted("/api/sync/progress");
    }

    /// <summary>
    /// Convenience overload: dispatches <paramref name="command"/> via <see cref="ISender"/>
    /// inside a fresh background scope and returns 202 Accepted immediately.
    /// </summary>
    internal static IResult AcceptCommand<TResponse>(
        IRequest<TResponse> command,
        string progressKey,
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime) =>
        AcceptAsync(
            async (sp, ct) => { await sp.GetRequiredService<ISender>().Send(command, ct); },
            progressKey, scopeFactory, progressService, lifetime);
}
