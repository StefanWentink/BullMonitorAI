import { Component, inject, OnInit, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatSelectModule } from '@angular/material/select';
import { MatFormFieldModule } from '@angular/material/form-field';
import { FormsModule } from '@angular/forms';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { TrackRecordResult } from '../../core/models/track-record.model';
import { TrackRecordChartComponent } from '../../shared/components/track-record-chart/track-record-chart.component';

@Component({
  selector: 'bm-track-record',
  standalone: true,
  imports: [
    DecimalPipe,
    MatCardModule, MatProgressSpinnerModule, MatButtonModule,
    MatIconModule, MatTooltipModule, MatSelectModule, MatFormFieldModule, FormsModule,
    TrackRecordChartComponent,
  ],
  templateUrl: './track-record.component.html',
  styleUrl: './track-record.component.scss',
})
export class TrackRecordComponent implements OnInit {
  private readonly svc = inject(StockAnalysisService);

  readonly loading = signal(false);
  readonly data = signal<TrackRecordResult | null>(null);
  readonly error = signal<string | null>(null);
  readonly selectedDays = signal(180);

  readonly dayOptions = [60, 90, 180, 365];

  showMethodology = false;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.svc.getTrackRecord(this.selectedDays()).subscribe({
      next: result => {
        this.data.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Failed to load track record data.');
        this.loading.set(false);
      },
    });
  }

  onDaysChange(days: number): void {
    this.selectedDays.set(days);
    this.load();
  }

  isWorking(): boolean {
    const d = this.data();
    if (!d || d.totalObservations < 50) return false;
    // Engine is working if hit rate 14d > 52% AND top bucket outperforms bottom bucket
    const topBucket = d.buckets.find(b => b.minScore === 80);
    const bottomBucket = d.buckets.find(b => b.minScore === 0);
    const hasGradient = topBucket && bottomBucket &&
      (topBucket.avgReturn14d ?? 0) > (bottomBucket.avgReturn14d ?? 0);
    return d.hitRate14d > 52 && !!hasGradient;
  }
}
