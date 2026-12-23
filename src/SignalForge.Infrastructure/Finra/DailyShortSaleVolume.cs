namespace SignalForge.Infrastructure.Finra;

internal sealed record DailyShortSaleVolume(
    DateOnly TradeDate,
    string Symbol,
    decimal ShortVolume,
    decimal ShortExemptVolume,
    decimal TotalVolume,
    string Market);
