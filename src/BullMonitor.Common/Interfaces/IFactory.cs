namespace BullMonitor.Common.Interfaces;

public interface IFactory<T>
{
    Task<T> Create(CancellationToken cancellationToken);
}

public interface IFactory<TIn, TOut>
{
    Task<TOut> Create(
        TIn value,
        CancellationToken cancellationToken);
}
