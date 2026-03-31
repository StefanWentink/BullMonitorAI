namespace BullMonitor.Data.Seeding.Interfaces;

/// <summary>
/// Interface for seeding entity type T into the database.
/// Each entity type has its own seeder implementation.
/// </summary>
/// <typeparam name="T">Entity type to seed</typeparam>
#pragma warning disable S2326 // Unused type parameters should be removed
public interface IEntitySeeder<T>
#pragma warning restore S2326 // Unused type parameters should be removed
    where T : class
{
    /// <summary>
    /// Seeds entities of type T into the database
    /// </summary>
    Task Seed(CancellationToken cancellationToken);
}
