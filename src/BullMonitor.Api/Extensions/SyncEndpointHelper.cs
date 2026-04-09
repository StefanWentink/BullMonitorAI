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
        Func<CancellationToken, Task> work,
        string progressKey,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime)
    {
        _ = Task.Run(async () =>
        {
            try { await work(lifetime.ApplicationStopping); }
            catch (Exception ex) { progressService.Finish(progressKey, $"Error: {ex.Message}"); }
        });
        return Results.Accepted("/api/sync/progress");
    }
}
