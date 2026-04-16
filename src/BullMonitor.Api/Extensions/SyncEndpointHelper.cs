using BullMonitor.Services.Stock.Services;
using MediatR;

namespace BullMonitor.Api.Extensions;

/// <summary>
/// Fires a long-running sync operation on a background thread and immediately returns
/// HTTP 202 Accepted.  Errors are forwarded to <see cref="SyncProgressService"/>
/// so the /api/sync/progress endpoint can surface them.
/// </summary>
/// <remarks>
/// A fresh DI scope is created inside the background task so that scoped services
/// (e.g. IMediator, DbContext) are not accessed after the request scope is disposed.
/// </remarks>
internal static class SyncEndpointHelper
{
    internal static IResult AcceptAsync(
        Func<IMediator, CancellationToken, Task> work,
        string progressKey,
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime)
    {
        _ = Task.Run(async () =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            try { await work(mediator, lifetime.ApplicationStopping); }
            catch (Exception ex) { progressService.Finish(progressKey, $"Error: {ex.Message}"); }
        });
        return Results.Accepted("/api/sync/progress");
    }
}
