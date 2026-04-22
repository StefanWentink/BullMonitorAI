namespace BullMonitor.Application.Mediator.Interfaces;

/// <summary>Marker interface for a request that returns <typeparamref name="TResponse"/>.</summary>
public interface IRequest<out TResponse> { }

/// <summary>Convenience marker for commands with no meaningful return value (returns <see cref="Unit"/>).</summary>
public interface IRequest : IRequest<Unit> { }
