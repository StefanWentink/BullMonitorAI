using BullMonitor.Application.Mediator.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Application.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all MediatR handlers (queries + commands).
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
        => services.AddApplicationHandlers(include: null);

    /// <summary>
    /// Registers only MediatR query handlers — used by the read API.
    /// Sync command handlers depend on import services and are excluded.
    /// </summary>
    public static IServiceCollection AddApplicationQueries(this IServiceCollection services)
        => services.AddApplicationHandlers(include: HandlerKind.Queries);

    /// <summary>
    /// Registers only MediatR command handlers — used by SyncWorker.
    /// Query handlers depend on analysis services and are excluded.
    /// </summary>
    public static IServiceCollection AddApplicationCommands(this IServiceCollection services)
        => services.AddApplicationHandlers(include: HandlerKind.Commands);

    private enum HandlerKind { Queries, Commands }

    private static IServiceCollection AddApplicationHandlers(
        this IServiceCollection services,
        HandlerKind? include)
    {
        var commandNamespace = typeof(ServiceCollectionExtensions).Namespace!
            .Replace(".Extensions", ".Commands");

        var assembly = typeof(ServiceCollectionExtensions).Assembly;
        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface) continue;

            var isCommand = type.Namespace == commandNamespace;
            if (include == HandlerKind.Queries && isCommand) continue;
            if (include == HandlerKind.Commands && !isCommand) continue;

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
