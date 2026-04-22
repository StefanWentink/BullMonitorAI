namespace BullMonitor.Application.Mediator.Interfaces;

/// <summary>Continuation delegate passed to each pipeline behaviour.</summary>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken cancellationToken);

/// <summary>
/// Cross-cutting pipeline step that wraps every request/response pair.
/// Behaviours execute in registration order; each must call <paramref name="next"/> to continue.
/// </summary>
public interface IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
