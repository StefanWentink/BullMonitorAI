using BullMonitor.Application.Mediator.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Application.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Register all IRequestHandler<TRequest, TResponse> implementations in this assembly.
        var assembly = typeof(ServiceCollectionExtensions).Assembly;
        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface) continue;
            foreach (var iface in type.GetInterfaces())
            {
                if (iface.IsGenericType &&
                    iface.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
                {
                    services.AddSingleton(iface, type);
                }
            }
        }

        return services.AddMediator();
    }
}
