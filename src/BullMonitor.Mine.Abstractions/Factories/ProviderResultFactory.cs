using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.Factories;

/// <summary>
/// Creates typed provider result failures from either an existing <see cref="ProviderResult"/>
/// (propagating its error details) or from raw parameters (for catch blocks / unknown errors).
/// </summary>
public static class ProviderResultFactory
{
    /// <summary>
    /// Creates a typed failure result, propagating <see cref="ProviderResult.ErrorMessage"/>,
    /// <see cref="ProviderResult.IsNotFound"/>, <see cref="ProviderResult.Symbol"/>,
    /// and <see cref="ProviderResult.ProviderName"/> from <paramref name="source"/>.
    /// </summary>
    public static T CreateFailure<T>(ProviderResult source)
        where T : ProviderResult, IProviderResultFactory<T>
        => T.CreateFailure(source);

    /// <summary>
    /// Creates a typed failure result, propagating <see cref="ProviderResult.ErrorMessage"/>,
    /// <see cref="ProviderResult.IsNotFound"/>, <see cref="ProviderResult.Symbol"/>,
    /// and <see cref="ProviderResult.ProviderName"/> from <paramref name="source"/>.
    /// and <see cref="ProviderResult.ProviderName"/> from <paramref name="other"/>.
    /// </summary>
    public static T MergeFailure<T>(ProviderResult source, ProviderResult other)
        where T : ProviderResult, IProviderResultFactory<T>
        => T.CreateFailure(ProviderFailureContext.Merge(source, other));

    /// <summary>
    /// Creates a typed failure result from raw parameters, for use in catch blocks
    /// or other cases where no source <see cref="ProviderResult"/> is available.
    /// </summary>
    public static T CreateFailure<T>(
        string symbol,
        ProviderName providerName,
        string? message = null,
        bool isNotFound = false)
        where T : ProviderResult, IProviderResultFactory<T>
        => T.CreateFailure(ProviderFailureContext.From(symbol, providerName, message, isNotFound));
}
