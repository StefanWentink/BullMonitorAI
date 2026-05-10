namespace BullMonitor.Common.Enums;

/// <summary>
/// Identifies a known external data provider.
/// Stored as a string in the database; values must match <c>IExternalDataProvider.GetProviderName()</c> output.
/// </summary>
public enum ProviderName
{
    None = 0,
    TipRanks = 1,
    YahooFinance = 2,
    ZacksRank = 3,
    Fmp = 4,
    Finra = 5,
    FinraShortVolume = 6,
    Edgar = 7,
    Finviz = 8,
    Polygon = 9
}
