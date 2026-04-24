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
}
