using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// Detects a single momentum signal from a stock's latest data snapshot.
/// Implementations are stateless — no instance state beyond injected options.
/// Returns <c>null</c> when the signal conditions are not met.
/// </summary>
public interface ISignalDetector
{
    MomentumSignal? Detect(StockAnalysisData data, DateOnly referenceDate);
}
