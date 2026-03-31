using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Seeding.Mappers;

/// <summary>
/// Maps a <c>(Sector, Industry)</c> string pair from stock seed files to the
/// corresponding <see cref="Industry"/> entity stored in the database.
/// Industry and sector data is loaded automatically on the first call to
/// <see cref="IMapper{TIn,TOut}.Map"/>.
/// </summary>
public interface IStockIndustryMapper
    : IMapper<(string? Sector, string? Industry), Industry>;
