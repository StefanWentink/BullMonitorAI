import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MacroRegime } from '../models/macro.model';

@Injectable({ providedIn: 'root' })
export class MacroService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  getRegime(): Observable<MacroRegime> {
    return this.http.get<MacroRegime>(`${this.base}/macro/regime`);
  }
}
