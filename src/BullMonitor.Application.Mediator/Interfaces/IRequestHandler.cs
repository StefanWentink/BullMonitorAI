namespace BullMonitor.Application.Mediator.Interfaces;

/// <summary>Handles a request of type <typeparamref name="TRequest"/> and returns <typeparamref name="TResponse"/>.</summary>
public interface IRequestHandler<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Convenience handler for commands with no meaningful return value.
/// Implement <see cref="Handle"/> returning <see cref="Unit.Value"/> after any awaited work.
/// </summary>
public interface IRequestHandler<TRequest> : IRequestHandler<TRequest, Unit>
    where TRequest : IRequest
{ }
