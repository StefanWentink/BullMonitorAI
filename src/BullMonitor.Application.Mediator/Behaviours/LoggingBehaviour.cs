using BullMonitor.Application.Mediator.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Application.Mediator.Behaviours;

internal sealed class LoggingBehaviour<TRequest, TResponse>(
    ILogger<LoggingBehaviour<TRequest, TResponse>> Logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        Logger.LogDebug("Handling {Request}", name);
        var response = await next(cancellationToken);
        Logger.LogDebug("Handled {Request}", name);
        return response;
    }
}
