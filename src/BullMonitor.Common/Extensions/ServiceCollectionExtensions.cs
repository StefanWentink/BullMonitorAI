using BullMonitor.Common.Interfaces;
using BullMonitor.Common.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Common.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBullMonitorCommon(this IServiceCollection services)
    {
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        return services;
    }
}
