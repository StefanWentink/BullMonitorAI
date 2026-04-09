namespace BullMonitor.Api.Contracts;

/// <summary>Payload for PATCH /api/stocks/{symbol}/industry.</summary>
internal record UpdateIndustryRequest(int IndustryId);
