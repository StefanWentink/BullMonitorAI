using BullMonitor.Application.Mediator.Behaviours;
using BullMonitor.Application.Mediator.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Application.Mediator.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMediator(this IServiceCollection services)
    {
        services.AddSingleton<ISender, Sender>();
        services.AddSingleton(typeof(IPipelineBehavior<,>), typeof(LoggingBehaviour<,>));

        return services;
    }
}
