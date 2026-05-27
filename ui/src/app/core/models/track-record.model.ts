export interface TrackRecordResult {
  totalObservations: number;
  earliestDate: string;
  latestDate: string;
  buckets: ScoreBucket[];
  hitRate7d: number;
  hitRate14d: number;
  hitRate28d: number;
}

export interface ScoreBucket {
  label: string;
  minScore: number;
  maxScore: number;
  count: number;
  avgReturn7d: number | null;
  avgReturn14d: number | null;
  avgReturn28d: number | null;
  winRate14d: number;
}
