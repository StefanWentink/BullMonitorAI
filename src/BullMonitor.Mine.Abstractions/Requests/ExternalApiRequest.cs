namespace BullMonitor.Mine.Abstractions.Requests;

/// <summary>
/// Carrier passed to <c>IExternalDataProvider&lt;T&gt;.GetSnapshot</c> that bundles the
/// stock symbol together with caller-controlled dataset options.
/// <para>
/// When <see cref="DataSets"/> is empty the provider falls back to its built-in defaults,
/// preserving full backward compatibility with import services that have not yet been migrated.
/// </para>
/// </summary>
public sealed class ExternalApiRequest
{
    /// <summary>Ticker symbol to fetch data for.</summary>
    public required string Symbol { get; init; }

    /// <summary>
    /// The ordered list of dataset sub-calls the provider should execute.
    /// Each entry independently controls pagination and the start date for that dataset.
    /// An empty list signals "use provider defaults" (backward-compatible behaviour).
    /// </summary>
    public IReadOnlyList<DataSetCall> DataSets { get; init; } = [];

    // ── Factories ─────────────────────────────────────────────────────────────

    /// <summary>Symbol-only request — provider uses its built-in defaults for all datasets.</summary>
    public static ExternalApiRequest For(string symbol)
        => new() { Symbol = symbol };

    /// <summary>Symbol + explicit dataset list.</summary>
    public static ExternalApiRequest For(string symbol, IEnumerable<DataSetCall> dataSets)
        => new() { Symbol = symbol, DataSets = [.. dataSets] };

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the first <see cref="DataSetCall"/> whose <see cref="DataSetCall.DataSet"/>
    /// equals <paramref name="dataSet"/>, or <see langword="null"/> when none is present.
    /// Use this in multi-dataset providers to dispatch per-enum-value.
    /// </summary>
    public DataSetCall? CallFor(Enum dataSet)
        => DataSets.FirstOrDefault(d => d.DataSet.Equals(dataSet));

    /// <summary>
    /// Returns the single entry when exactly one <see cref="DataSetCall"/> is present,
    /// regardless of its <see cref="DataSetCall.DataSet"/> value.
    /// Convenience shortcut for single-dataset providers (e.g. individual Finra endpoints).
    /// </summary>
    public DataSetCall? SingleCall
        => DataSets.Count == 1 ? DataSets[0] : null;

    /// <summary>
    /// <see langword="true"/> when no <see cref="DataSetCall"/> entries were specified,
    /// meaning there is nothing to fetch and the provider call should be skipped.
    /// </summary>
    public bool IsEmpty => DataSets.Count == 0;
}
