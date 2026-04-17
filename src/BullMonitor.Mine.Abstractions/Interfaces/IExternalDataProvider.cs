using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Requests;

namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Marker interface shared by all external data provider interfaces.
/// Enables the <see cref="Extensions.ProviderExtensions.GetProviderName"/> extension method.
/// </summary>
public interface IExternalDataProvider<T> : IExternalDataProvider
{
    /// <summary>
    /// Fetches a snapshot using a caller-controlled <see cref="ExternalApiRequest"/> that can specify
    /// which datasets to call, whether to paginate each one, and from which start date.
    /// All providers must implement this method.
    /// </summary>
    Task<T?> GetSnapshot(ExternalApiRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Convenience overload that wraps the bare symbol in an <see cref="ExternalApiRequest"/>
    /// and delegates to <see cref="GetSnapshot(ExternalApiRequest,CancellationToken)"/>.
    /// Providers do not need to override this.
    /// </summary>
    Task<T?> GetSnapshot(string symbol, CancellationToken cancellationToken)
        => GetSnapshot(ExternalApiRequest.For(symbol), cancellationToken);
}

public interface IExternalDataProvider
{
    ProviderName ProviderName { get; }
}
