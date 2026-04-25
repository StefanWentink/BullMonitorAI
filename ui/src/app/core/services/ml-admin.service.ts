import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MlModelDescriptor, TrainingSessionResponse } from '../models/ml-admin.model';

@Injectable({ providedIn: 'root' })
export class MlAdminService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  getModels(): Observable<MlModelDescriptor[]> {
    return this.http.get<MlModelDescriptor[]>(`${this.base}/ml/models`);
  }

  getTrainStatus(): Observable<TrainingSessionResponse> {
    return this.http.get<TrainingSessionResponse>(`${this.base}/ml/models/train-status`);
  }

  trainModel(modelName: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.base}/ml/models/${modelName}/train`, {});
  }

  trainAll(): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.base}/ml/models/train-all`, {});
  }
}
