using BullMonitor.Mine.Abstractions.Factories;

namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Enables <see cref="ProviderResultFactory.CreateFailure{T}(ProviderResult)"/> to construct
/// a typed failure result from any <see cref="ProviderResult"/> source.
/// </summary>
public interface IProviderResultFactory<out T> where T : ProviderResult
{
    static abstract T CreateFailure(ProviderResult source);
}
