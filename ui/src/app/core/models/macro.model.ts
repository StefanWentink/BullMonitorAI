export interface MacroObservationPoint {
  date: string;
  value: number;
}

export interface MacroRegime {
  regimeLabel: string;
  bearishSignalCount: number;
  yieldCurveSpread: number | null;
  yieldCurveDate: string | null;
  yieldCurveTrend: MacroObservationPoint[];
  /** 30-day change in yield curve spread. Pre-computed by the backend. */
  yieldCurveDelta: number | null;
  /** "positive" | "negative" | "" — steepening is bullish. Pre-computed by the backend. */
  yieldCurveSignal: string;
  fedFundsRate: number | null;
  fedFundsDate: string | null;
  fedFundsTrend: MacroObservationPoint[];
  /** 30-day change in Fed Funds rate. Pre-computed by the backend. */
  fedFundsDelta: number | null;
  /** "positive" | "negative" | "" — cutting is bullish. Pre-computed by the backend. */
  fedFundsSignal: string;
  vixClose: number | null;
  vixDate: string | null;
  vixTrend: MacroObservationPoint[];
  /** 30-day change in VIX. Pre-computed by the backend. */
  vixDelta: number | null;
  /** "positive" | "negative" | "" — falling VIX is bullish. Pre-computed by the backend. */
  vixSignal: string;
  fetchedAt: string;
}
