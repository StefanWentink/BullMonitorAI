export interface MlModelMetrics {
  trainedUtc: string;
  totalRows: number;
  positiveRows: number;
  positiveRatePct: number;
  trainingFrom: string;
  trainingTo: string;
  accuracy: number;
  auc: number;
  f1Score: number;
  logLoss: number;
}

export interface MlModelDescriptor {
  name: string;
  description: string;
  modelPath: string;
  sidecarPath: string;
  modelExists: boolean;
  metrics: MlModelMetrics | null;
  qualityAssessment: string;
  suggestedAction: string;
  isStale: boolean;
  state: 'Enabled' | 'Frozen' | 'Disabled';
}

export type TrainingRunStatus = 'Idle' | 'Running' | 'Completed';
export type ModelTrainingStatus = 'Queued' | 'Loading' | 'Training' | 'Saved' | 'Skipped' | 'Failed';

export interface ModelTrainingResult {
  modelName: string;
  status: ModelTrainingStatus;
  startedUtc: string | null;
  finishedUtc: string | null;
  reason: string | null;
  applicableRows: number;
  positiveRows: number;
  auc: number | null;
}

export interface TrainingSessionResponse {
  runStatus: TrainingRunStatus;
  startedUtc: string | null;
  finishedUtc: string | null;
  results: ModelTrainingResult[];
}
