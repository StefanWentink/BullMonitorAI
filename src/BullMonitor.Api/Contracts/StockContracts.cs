using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Api.Contracts;

/// <summary>Payload for PATCH /api/stocks/{symbol}/industry.</summary>
internal record UpdateIndustryRequest(int IndustryId);

/// <summary>Paged response for GET /api/analysis.</summary>
internal record RankedStocksResponse(
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<StockSummaryResult> Items);
