using BullMonitor.Application.Mediator.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Application.Mediator;

internal interface IHandlerWrapper<TResponse>
{
    Task<TResponse> Handle(object request, CancellationToken cancellationToken);
}

internal sealed class HandlerWrapper<TRequest, TResponse>(
    IRequestHandler<TRequest, TResponse> Handler,
    IEnumerable<IPipelineBehavior<TRequest, TResponse>> Behaviors)
    : IHandlerWrapper<TResponse>
    where TRequest : IRequest<TResponse>
{
    public Task<TResponse> Handle(object request, CancellationToken cancellationToken)
        => HandleCore((TRequest)request, cancellationToken);

    private Task<TResponse> HandleCore(TRequest request, CancellationToken cancellationToken)
    {
        RequestHandlerDelegate<TResponse> pipeline = ct => Handler.Handle(request, ct);

        foreach (var behavior in Behaviors.Reverse())
        {
            var capturedBehavior = behavior;
            var capturedNext = pipeline;
            pipeline = ct => capturedBehavior.Handle(request, capturedNext, ct);
        }

        return pipeline(cancellationToken);
    }
}

/// <summary>
/// Default <see cref="ISender"/> implementation.
/// Resolves the matching <see cref="IRequestHandler{TRequest,TResponse}"/> and registered
/// <see cref="IPipelineBehavior{TRequest,TResponse}"/> instances, builds the pipeline, invokes it.
/// </summary>
internal sealed class Sender(IServiceProvider ServiceProvider) : ISender
{
    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        var wrapperType = typeof(HandlerWrapper<,>).MakeGenericType(request.GetType(), typeof(TResponse));
        var wrapper = (IHandlerWrapper<TResponse>)ActivatorUtilities.CreateInstance(ServiceProvider, wrapperType);
        return wrapper.Handle(request, cancellationToken);
    }
}
