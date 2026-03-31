namespace BullMonitor.Common.Interfaces;

public interface IMapper<TIn, TOut>
{
    Task<TOut> Map(
        TIn value,
        CancellationToken cancellationToken);
}
