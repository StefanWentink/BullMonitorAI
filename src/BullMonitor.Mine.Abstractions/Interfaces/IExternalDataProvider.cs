using BullMonitor.Common.Enums;

namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Marker interface shared by all external data provider interfaces.
/// Enables the <see cref="Extensions.ProviderExtensions.GetProviderName"/> extension method.
/// </summary>
public interface IExternalDataProvider<T> : IExternalDataProvider
{
    Task<T?> GetSnapshot(string symbol, CancellationToken cancellationToken);
}

public interface IExternalDataProvider
{
    ProviderName ProviderName { get; }
}
