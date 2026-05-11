using System.Linq.Expressions;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Generic query surface for entities. All complex query parameters are
/// encapsulated in <see cref="IQueryCommand{T,TProjection}"/>.
/// </summary>
public interface IEntityQuery<T>
    where T : class
{
    /// <summary>Returns all matches projected by the command.</summary>
    Task<List<TProjection>> Get<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns exactly one match, or <see langword="null"/> when nothing is found.
    /// No ordering is expected — use <see cref="First{TProjection}"/> for ordered queries.
    /// </summary>
    Task<TProjection?> Single<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the first match by the command's ordering, or <see langword="null"/>
    /// when nothing is found. At least one order clause should be present.
    /// </summary>
    Task<TProjection?> First<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken);

    /// <summary>Returns the number of matching rows.</summary>
    Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken);

    /// <summary>
    /// Groups rows by a key, applies a projection per group, and returns the results.
    /// Conditions are applied as WHERE (before GROUP BY). Orders apply to the projected result.
    /// </summary>
    Task<List<TProjection>> GetGrouped<TKey, TProjection>(
        IGroupedQueryCommand<T, TKey, TProjection> command,
        CancellationToken cancellationToken);
}
