export interface MacroObservationPoint {
  date: string;
  value: number;
}

export interface MacroRegime {
  regimeLabel: string;
  bearishSignalCount: number;
  yieldCurveSpread: number | null;
  yieldCurveDate: string | null;
  fedFundsRate: number | null;
  fedFundsDate: string | null;
  vixClose: number | null;
  vixDate: string | null;
  fetchedAt: string;
  yieldCurveTrend: MacroObservationPoint[];
  fedFundsTrend: MacroObservationPoint[];
  vixTrend: MacroObservationPoint[];
}
