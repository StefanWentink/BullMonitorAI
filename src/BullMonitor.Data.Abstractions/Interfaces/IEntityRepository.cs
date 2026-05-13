namespace BullMonitor.Data.Abstractions.Interfaces
{
    public interface IEntityRepository<T>
        where T : class
    {
        Task<T> Insert(
            T value,
            CancellationToken cancellationToken);

        Task<List<T>> Insert(
            List<T> value,
            CancellationToken cancellationToken);

        Task<T> Update(
            T value,
            CancellationToken cancellationToken);

            Task<List<T>> Update(
                List<T> value,
                CancellationToken cancellationToken);

            Task Delete(
                T value,
                CancellationToken cancellationToken);

            Task Delete(
                List<T> value,
                CancellationToken cancellationToken);
        }
}
