namespace BullMonitor.Mine.Abstractions.Requests;

/// <summary>
/// Describes one dataset sub-call within an <see cref="ExternalApiRequest"/>.
/// The <paramref name="DataSet"/> value is a provider-specific enum (e.g. <c>FinraDataSet</c>)
/// boxed to <see cref="Enum"/> so the request type stays non-generic.
/// </summary>
/// <param name="DataSet">Which sub-function / dataset to invoke.</param>
/// <param name="Paginate">
/// <see langword="true"/> — keep fetching until a partial page signals end-of-data.
/// <see langword="false"/> (default) — single request only.
/// </param>
/// <param name="Since">
/// Earliest date to include. <see langword="null"/> means the provider uses its own
/// built-in default window (e.g. rolling 6 months).
/// </param>
public sealed record DataSetCall(
    Enum      DataSet,
    bool      Paginate = false,
    DateOnly? Since    = null);
