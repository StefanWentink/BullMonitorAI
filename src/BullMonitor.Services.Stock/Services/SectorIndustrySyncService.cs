using System.Diagnostics;
using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;
using stockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// For every active stock assigned to an UNKNOWN industry, fetches TipRanks company data,
/// matches the raw sector/industry strings against existing entities using
/// <see cref="SectorIndustryMatcher.IsMatch"/>, creates missing ones, and updates the stock.
/// Processing is sequential — TipRanks enforces rate-limiting inside <c>GetSnapshot</c>.
/// </summary>
internal sealed class SectorIndustrySyncService(
    IEntityQueryService<stockEntity> StockQuery,
    IEntityQueryService<Sector> SectorQuery,
    IEntityQueryService<Industry> IndustryQuery,
    IEntityRepositoryService<Sector> SectorRepository,
    IEntityRepositoryService<Industry> IndustryRepository,
    IEntityRepositoryService<stockEntity> StockRepository,
    IExternalDataProvider<ProviderResult<TipRanksData>> SnapshotProvider,
    ILogger<SectorIndustrySyncService> Logger)
    : ISectorIndustrySyncService
{
    // External API sector name variants that do not match canonical Sector.Name directly.
    private static readonly Dictionary<string, string> SectorAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["information technology"] = "TECHNOLOGY",
            ["healthcare"] = "HEALTHCARE",
            ["financials"] = "FINANCIALS",
            ["financial services"] = "FINANCIALS",
            ["consumer cyclical"] = "CONSUMER_DISC",
            ["consumer defensive"] = "CONSUMER_STAP",
            ["materials"] = "MATERIALS",
            ["communication services"] = "COMMUNICATION",
            ["miscellaneous"] = "UNKNOWN",
        };

    public async Task<StockImportResult> SyncAsync(CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();

        // Load all reference data into local lists so we can grow them during the loop
        // without invalidating the singleton cache services.
        var sectors = await SectorQuery.Get(new QueryCommand<Sector>(), cancellationToken);
        var industries = await IndustryQuery.Get(new QueryCommand<Industry>(), cancellationToken);

        var unknownIndustryIds = industries
            .Where(i => i.Code.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase)
                     || i.Code.EndsWith("_UNKNOWN", StringComparison.OrdinalIgnoreCase))
            .Select(i => i.Id)
            .ToHashSet();

        var candidateCommand = new QueryCommand<stockEntity>();
        candidateCommand.AddCondition(s =>
            s.IsActive
            && unknownIndustryIds.Contains(s.IndustryId)
            && !s.ProviderAvailabilities.Any(a => a.ProviderName == Common.Enums.ProviderName.TipRanks && !a.IsKnown));
        var candidates = await StockQuery.Get(candidateCommand, cancellationToken);

        Logger.LogInformation(
            "SectorIndustrySync: {Count} active stocks with unresolved industry", candidates.Count);

        int updated = 0, skipped = 0, sectorsCreated = 0, industriesCreated = 0;

        foreach (var stock in candidates)
        {
            try
            {
                var providerResult = await SnapshotProvider.GetSnapshot(stock.Symbol, cancellationToken);

                if (providerResult is not { IsSuccess: true, Result.Snapshot: { } snap })
                {
                    var message = $"Sector/industry sync stopped: TipRanks fetch failed for {stock.Symbol}: {providerResult?.ErrorMessage ?? "snapshot missing"}";
                    Logger.LogWarning("{Message}", message);
                    return new StockImportResult
                    {
                        IsSuccess = false,
                        ErrorMessage = message,
                        ItemsUpdated = updated,
                        ItemsSkipped = skipped,
                        Duration = sw.Elapsed
                    };
                }

                if (snap.Sector is null && snap.Industry is null)
                {
                    Logger.LogDebug(
                        "SectorIndustrySync {Symbol}: TipRanks response carries no sector/industry", stock.Symbol);
                    skipped++;
                    continue;
                }

                (Sector resolvedSector, bool sectorWasCreated) =
                    await ResolveOrCreateSector(snap.Sector, sectors, cancellationToken);
                if (sectorWasCreated) sectorsCreated++;

                (Industry resolvedIndustry, bool industryWasCreated) =
                    await ResolveOrCreateIndustry(snap.Sector, snap.Industry, resolvedSector, industries, cancellationToken);
                if (industryWasCreated) industriesCreated++;

                // Skip if the resolved industry is still UNKNOWN or the same as before.
                if (resolvedIndustry.Id == stock.IndustryId
                    || unknownIndustryIds.Contains(resolvedIndustry.Id))
                {
                    Logger.LogDebug(
                        "SectorIndustrySync {Symbol}: resolved to UNKNOWN — no improvement, skipping", stock.Symbol);
                    skipped++;
                    continue;
                }

                stock.IndustryId = resolvedIndustry.Id;
                stock.UpdatedAt = DateTime.UtcNow;
                await StockRepository.Update(stock, cancellationToken);
                updated++;

                Logger.LogInformation(
                    "SectorIndustrySync {Symbol}: → {Sector} / {Industry}{SectorTag}{IndustryTag}",
                    stock.Symbol, resolvedSector.Name, resolvedIndustry.Name,
                    sectorWasCreated ? " (sector created)" : string.Empty,
                    industryWasCreated ? " (industry created)" : string.Empty);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "SectorIndustrySync {Symbol}: unexpected error", stock.Symbol);
                skipped++;
            }
        }

        sw.Stop();
        Logger.LogInformation(
            "SectorIndustrySync complete: updated={Updated}, skipped={Skipped}, " +
            "sectorsCreated={SC}, industriesCreated={IC}, duration={Duration:F1}s",
            updated, skipped, sectorsCreated, industriesCreated, sw.Elapsed.TotalSeconds);

        return new StockImportResult
        {
            IsSuccess = true,
            ItemsUpdated = updated,
            ItemsSkipped = skipped,
            Duration = sw.Elapsed,
            Metadata = new Dictionary<string, object>
            {
                ["sectorsCreated"] = sectorsCreated,
                ["industriesCreated"] = industriesCreated,
                ["stocksEvaluated"] = candidates.Count,
            },
        };
    }

    // ── Sector resolution ─────────────────────────────────────────────────────

    private async Task<(Sector Sector, bool WasCreated)> ResolveOrCreateSector(
        string? rawSector,
        List<Sector> sectors,
        CancellationToken cancellationToken)
    {
        if (rawSector is null)
        {
            var globalUnknown = sectors.First(s =>
                s.Code.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase));
            return (globalUnknown, false);
        }

        // 1. Canonical fuzzy match on Name, Description, or Code
        var match = sectors.FirstOrDefault(s => MatchesSector(s, rawSector));
        if (match is not null) return (match, false);

        // 2. Alias map (e.g. "financials" → "FINANCIALS" code)
        if (SectorAliases.TryGetValue(rawSector, out var aliasCode))
        {
            match = sectors.FirstOrDefault(s =>
                s.Code.Equals(aliasCode, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return (match, false);
        }

        // 3. Create new sector
        var code = EnsureUniqueCode(
            ToCode(rawSector),
            sectors.Select(s => s.Code));

        var newSector = new Sector
        {
            Code = code,
            Name = ToTitleCase(rawSector),
            DisplayOrder = sectors.Count > 0 ? sectors.Max(s => s.DisplayOrder) + 10 : 10,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        newSector = await SectorRepository.Insert(newSector, cancellationToken);
        sectors.Add(newSector);

        Logger.LogInformation("SectorIndustrySync: created new sector {Code} ({Name})", newSector.Code, newSector.Name);
        return (newSector, true);
    }

    // ── Industry resolution ───────────────────────────────────────────────────

    private async Task<(Industry Industry, bool WasCreated)> ResolveOrCreateIndustry(
        string? rawSector,
        string? rawIndustry,
        Sector sector,
        List<Industry> industries,
        CancellationToken cancellationToken)
    {
        if (rawIndustry is null)
        {
            var fallback = industries.FirstOrDefault(i =>
                    i.SectorId == sector.Id
                    && i.Code.EndsWith("_UNKNOWN", StringComparison.OrdinalIgnoreCase))
                ?? industries.First(i =>
                    i.Code.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase));
            return (fallback, false);
        }

        // Match within sector: exclude UNKNOWN placeholders, then prefer industries whose
        // description has a direct token match with the raw value (no synonym expansion)
        // over those that only match via broad semantic synonyms on the name field.
        // This prevents e.g. "Healthcare Providers" (higher DisplayOrder) from beating
        // "Healthcare Equipment" when the raw value is "Medical - Devices".
        var match = industries
            .Where(i => i.SectorId == sector.Id
                     && MatchesIndustry(i, rawIndustry)
                     && !i.Code.EndsWith("_UNKNOWN", StringComparison.OrdinalIgnoreCase)
                     && !i.Code.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i =>
                SectorIndustryMatcher.HasTokenOverlap(i.Description, rawIndustry) ? 1 : 0)
            .ThenByDescending(i => i.DisplayOrder)
            .FirstOrDefault();

        if (match is not null)
            return (match, false);

        // Create new industry under this sector
        var baseCode = sector.Code + "_" + ToCode(rawIndustry);
        var code = EnsureUniqueCode(baseCode, industries.Select(i => i.Code));

        var sectorSpecificIndustries = industries
            .Where(i => i.SectorId == sector.Id
                     && !i.Code.EndsWith("_UNKNOWN", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var nextOrder = sectorSpecificIndustries.Count > 0
            ? sectorSpecificIndustries.Max(i => i.DisplayOrder) + 1
            : 50;

        var newIndustry = new Industry
        {
            Code = code,
            Name = ToTitleCase(rawIndustry),
            Description = ToTitleCase(rawIndustry),
            SectorId = sector.Id,
            DisplayOrder = nextOrder,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        newIndustry = await IndustryRepository.Insert(newIndustry, cancellationToken);
        industries.Add(newIndustry);

        Logger.LogInformation(
            "SectorIndustrySync: created new industry {Code} ({Name}) under sector {Sector} ({RawSector})",
            newIndustry.Code, newIndustry.Name, sector.Name, rawSector);
        return (newIndustry, true);
    }

    // ── Match helpers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Checks Name and Code against the raw value.
    /// Sector descriptions are broad multi-phrase strings that cause false positives
    /// (e.g. "communications equipment" in the Technology description matching a raw
    /// value of "CommunicationServices"). Name/Code matching is always sufficient for
    /// top-level sector classification.
    /// </summary>
    private static bool MatchesSector(Sector sector, string raw) =>
        SectorIndustryMatcher.IsMatch(sector.Name, raw)
        || SectorIndustryMatcher.IsMatch(sector.Code, raw);

    private static bool MatchesIndustry(Industry industry, string raw) =>
        SectorIndustryMatcher.IsMatch(industry.Name, raw)
        || SectorIndustryMatcher.IsMatch(industry.Code, raw)
        || SectorIndustryMatcher.IsMatchInDescription(industry.Description, raw);

    // ── Utilities ─────────────────────────────────────────────────────────────

    private static string ToCode(string name) =>
        name.ToUpperInvariant()
            .Replace("&", "AND")
            .Replace("-", "_")
            .Replace(",", string.Empty)
            .Replace(".", string.Empty)
            .Trim()
            .Replace(' ', '_');

    private static string ToTitleCase(string name) =>
        System.Globalization.CultureInfo.InvariantCulture.TextInfo
            .ToTitleCase(name.ToLowerInvariant());

    /// <summary>
    /// Appends <c>_2</c>, <c>_3</c>, … until the code is unique within <paramref name="existing"/>.
    /// </summary>
    private static string EnsureUniqueCode(string candidate, IEnumerable<string> existing)
    {
        var set = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        if (!set.Contains(candidate)) return candidate;

        for (var i = 2; i < 100; i++)
        {
            var suffixed = $"{candidate}_{i}";
            if (!set.Contains(suffixed)) return suffixed;
        }

        return candidate + "_X";
    }
}
