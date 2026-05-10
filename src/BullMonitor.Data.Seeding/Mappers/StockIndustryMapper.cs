using BullMonitor.Common.Interfaces;
using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Seeding.Mappers;

/// <summary>
/// Maps raw sector and industry strings from seed files to <see cref="Industry"/> entities
/// already present in the database.
///
/// Resolution order per stock:
///   1. Resolve the sector via <see cref="SectorIndustryMatcher.IsMatch"/> or a static alias.
///   2. <see cref="SectorIndustryMatcher.IsMatch"/> on <see cref="Industry.Name"/> within
///      that sector, ordered by <see cref="Industry.DisplayOrder"/> descending so that specific
///      industries win over UNKNOWN fallbacks (DisplayOrder 99).
///   3. Sector-level fallback: the UNKNOWN industry for the matched sector.
///   4. Global fallback: the UNKNOWN industry.
///
/// <see cref="Industry"/> and <see cref="Sector"/> entities are loaded from the database
/// automatically on the first call to <see cref="IMapper{TIn,TOut}.Map"/>.
/// </summary>
internal sealed class StockIndustryMapper(
    IEntityQueryService<Industry> industryQuery,
    IEntityQueryService<Sector> sectorQuery) : IStockIndustryMapper
{
    // Alternative/legacy sector name variants not stored as canonical Sector.Name in the DB.
    // Mapped to sector codes so they can be resolved to loaded Sector entities.
    private static readonly Dictionary<string, string> SectorAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["information technology"] = "TECHNOLOGY",
            ["healthcare"]             = "HEALTHCARE",
            ["financials"]             = "FINANCIALS",
            ["financial services"]     = "FINANCIALS",
            ["consumer cyclical"]      = "CONSUMER_DISC",
            ["consumer defensive"]     = "CONSUMER_STAP",
            ["materials"]              = "MATERIALS",
            ["communication services"] = "COMMUNICATION",
            ["miscellaneous"]          = "UNKNOWN",
        };

    // Backing fields for the auto-loaded entity collections
    private List<Industry>? _industries;
    private List<Sector>?   _sectors;

    /// <inheritdoc/>
    public async Task<Industry> Map(
        (string? Sector, string? Industry) value,
        CancellationToken cancellationToken)
    {
        var (rawSector, rawIndustry) = value;
        var industries = await GetIndustriesAsync(cancellationToken);
        var sectors    = await GetSectorsAsync(cancellationToken);

        // 1. Resolve sector — canonical SmartCompare first, then alias fallback
        var sector = sectors.FirstOrDefault(s => SectorIndustryMatcher.IsMatch(s.Name, rawSector))
            ?? (SectorAliases.TryGetValue(rawSector ?? string.Empty, out var code)
                ? sectors.FirstOrDefault(s => s.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
                : null);

        if (sector is not null)
        {
            // 2. SmartCompare match within sector, ordered so specific industries beat UNKNOWN (99)
            var match = industries
                .Where(i => i.SectorId == sector.Id && SectorIndustryMatcher.IsMatch(i.Name, rawIndustry))
                .OrderByDescending(i => i.DisplayOrder)
                .FirstOrDefault();
            if (match is not null)
                return match;

            // 3. Sector-level UNKNOWN fallback
            var sectorUnknown = industries
                .FirstOrDefault(i => i.SectorId == sector.Id
                    && i.Code.EndsWith("_UNKNOWN", StringComparison.OrdinalIgnoreCase));
            if (sectorUnknown is not null)
                return sectorUnknown;
        }

        // 4. Global fallback
        return industries.First(i => i.Code == "UNKNOWN");
    }

    // Auto-loads the industry collection into its backing field on first access
    private ValueTask<List<Industry>> GetIndustriesAsync(CancellationToken cancellationToken) =>
        _industries is not null
            ? ValueTask.FromResult(_industries)
            : new ValueTask<List<Industry>>(LoadIndustriesAsync(cancellationToken));

    private async Task<List<Industry>> LoadIndustriesAsync(CancellationToken cancellationToken) =>
        _industries = await industryQuery.Get(new QueryCommand<Industry>(), cancellationToken);

    // Auto-loads the sector collection into its backing field on first access
    private ValueTask<List<Sector>> GetSectorsAsync(CancellationToken cancellationToken) =>
        _sectors is not null
            ? ValueTask.FromResult(_sectors)
            : new ValueTask<List<Sector>>(LoadSectorsAsync(cancellationToken));

    private async Task<List<Sector>> LoadSectorsAsync(CancellationToken cancellationToken) =>
        _sectors = await sectorQuery.Get(new QueryCommand<Sector>(), cancellationToken);
}
