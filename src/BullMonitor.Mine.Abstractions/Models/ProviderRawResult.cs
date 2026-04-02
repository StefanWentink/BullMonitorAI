using BullMonitor.Common.Enums;

namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Enables <see cref="ProviderResultFactory.CreateFailure{T}(ProviderResult)"/> to construct
/// a typed failure result from any <see cref="ProviderResult"/> source.
/// </summary>
public interface IProviderResultFactory<T> where T : ProviderResult
{
    static abstract T CreateFailure(ProviderResult source);
}

/// <summary>
/// Common base for all provider result wrappers.
/// Contains the metadata fields shared by every query result.
/// </summary>
public class ProviderRawResult : ProviderResult
{
    /// <summary>Raw JSON response from the provider, for diagnostics.</summary>
    public string? RawDataJson { get; init; }
}

/// <summary>
/// Common base for all provider result wrappers.
/// Contains the metadata fields shared by every query result.
/// </summary>
public class ProviderResult<T>
    : ProviderResult
    , IProviderResultFactory<ProviderResult<T>>
    where T : class
{
    public T? Result { get; init; } = null;

    public static ProviderResult<T> CreateFailure(ProviderResult source) => new()
    {
        Symbol = source.Symbol,
        ProviderName = source.ProviderName,
        IsSuccess = false,
        IsNotFound = source.IsNotFound,
        ErrorMessage = source.ErrorMessage
    };
}

/// <summary>
/// Common base for all provider result wrappers.
/// Contains the metadata fields shared by every query result.
/// </summary>
public abstract class ProviderResult
{
    public required string Symbol { get; init; }
    public required ProviderName ProviderName { get; init; }
    public DateTimeOffset RetrievedAt { get; init; } = DateTimeOffset.UtcNow;

    public bool IsSuccess { get; init; } = true;
    public bool IsNotFound { get; init; } = false;
    public string? ErrorMessage { get; init; } = null;
}

/// <summary>
/// Concrete <see cref="ProviderResult"/> used as a value-carrier inside
/// <see cref="ProviderResultFactory"/> when constructing a failure from raw parameters.
/// </summary>
internal sealed class ProviderFailureContext : ProviderResult
{
    internal static ProviderFailureContext Merge(
        ProviderResult source,
        ProviderResult other)
        => new()
        {
            Symbol = string.IsNullOrWhiteSpace(source.Symbol)
                ? source.Symbol
                : other.Symbol,
            ProviderName = source.ProviderName,
            IsSuccess = source.IsSuccess && other.IsSuccess,
            IsNotFound = source.IsNotFound || other.IsNotFound,
            ErrorMessage = string.IsNullOrWhiteSpace(source.ErrorMessage)
                ? source.ErrorMessage
                : other.ErrorMessage,
        };

    internal static ProviderFailureContext From(
        string symbol,
        ProviderName providerName,
        string? message = null,
        bool isNotFound = false)
        => new()
        {
            Symbol = symbol,
            ProviderName = providerName,
            IsSuccess = false,
            IsNotFound = isNotFound,
            ErrorMessage = message
        };
}
