using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Api.Contracts;

/// <summary>Payload for PATCH /api/stocks/{symbol}/industry.</summary>
internal record UpdateIndustryRequest(int IndustryId);

/// <summary>Paged response for GET /api/analysis (legacy full-scoring fallback).</summary>
internal record RankedStocksResponse(
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<StockSummaryResult> Items,
    DateTimeOffset ComputedAt);

/// <summary>Paged response for GET /api/analysis (fast path from StockScoreHistory).</summary>
internal record RankedSnapshotsResponse(
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<RankedStockSnapshot> Items,
    DateTimeOffset ComputedAt);

/// <summary>Summary projection for stock list endpoints.</summary>
internal record StockSummaryProjection(string Symbol, string Name, string Exchange, string Sector);

/// <summary>Detail projection for single-stock endpoints.</summary>
internal record StockDetailProjection(string Symbol, string Name, string Exchange, string Sector, string Industry, string? Description);

/// <summary>Projection for sector reference data.</summary>
internal record SectorProjection(int Id, string Name);

/// <summary>Projection for industry reference data.</summary>
internal record IndustryProjection(int Id, string Name, int SectorId);
