namespace BullMonitor.Common.Enums;

/// <summary>
/// Identifies a known external data provider.
/// Stored as a string in the database; values must match <c>IExternalDataProvider.GetProviderName()</c> output.
/// </summary>
public enum ProviderName
{
    TipRanks,
    YahooFinance,
    ZacksRank,
    Fmp
}
