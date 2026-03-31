using BullMonitor.Common.Interfaces;

namespace BullMonitor.Data.Seeding.Interfaces;

/// <summary>
/// Factory interface for creating seed data for entity type T.
/// Inherits from IFactory to maintain consistency with existing factory patterns.
/// Enables dependency injection and testing of seed data generation.
/// </summary>
/// <typeparam name="T">Entity type to create seed data for</typeparam>
public interface ISeedDataFactory<T> : IFactory<List<T>>
    where T : class
{ }
