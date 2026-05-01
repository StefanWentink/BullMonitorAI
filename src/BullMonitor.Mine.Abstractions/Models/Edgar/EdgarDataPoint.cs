namespace BullMonitor.Mine.Abstractions.Edgar;

/// <summary>
/// A single XBRL-reported data point for one financial concept.
/// Each row from the <c>companyfacts</c> endpoint becomes one of these.
/// </summary>
/// <param name="End">Period end date (balance-sheet instant or income-statement period end).</param>
/// <param name="Start">Period start date; null for point-in-time (instant) values.</param>
/// <param name="Value">Reported value in the native unit (USD, shares, USD/shares, …).</param>
/// <param name="FiscalYear">Fiscal year as reported (e.g. 2025). Null for some older filings.</param>
/// <param name="FiscalPeriod">Fiscal period label: "FY", "Q1", "Q2", "Q3", "Q4". Null for some older filings.</param>
/// <param name="Form">SEC form type: "10-K", "10-Q", "20-F", etc.</param>
public readonly record struct EdgarDataPoint(
    DateOnly  End,
    DateOnly? Start,
    decimal   Value,
    int?      FiscalYear,
    string?   FiscalPeriod,
    string    Form);
