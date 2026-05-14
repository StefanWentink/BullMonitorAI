using BullMonitor.Application.Mediator.Interfaces;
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
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime)
    {
        progressService.Start(progressKey, 0);

        _ = Task.Run(async () =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                await work(scope.ServiceProvider, lifetime.ApplicationStopping);
                progressService.Finish(progressKey, "Completed");
            }
            catch (Exception ex) { progressService.Finish(progressKey, $"Error: {ex.Message}"); }
        });
        return Results.Accepted("/api/sync/progress");
    }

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
