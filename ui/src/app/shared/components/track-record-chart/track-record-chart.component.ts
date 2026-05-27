import { Component, computed, input } from '@angular/core';
import { DecimalPipe, SlicePipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TrackRecordResult } from '../../../core/models/track-record.model';

@Component({
  selector: 'bm-track-record-chart',
  standalone: true,
  imports: [DecimalPipe, SlicePipe, MatTooltipModule],
  templateUrl: './track-record-chart.component.html',
  styleUrl: './track-record-chart.component.scss',
})
export class TrackRecordChartComponent {
  readonly data = input.required<TrackRecordResult>();

  readonly maxAbsReturn = computed(() => {
    const buckets = this.data().buckets;
    let max = 1;
    for (const b of buckets) {
      if (b.avgReturn7d != null) max = Math.max(max, Math.abs(b.avgReturn7d));
      if (b.avgReturn14d != null) max = Math.max(max, Math.abs(b.avgReturn14d));
      if (b.avgReturn28d != null) max = Math.max(max, Math.abs(b.avgReturn28d));
    }
    return max;
  });

  barWidth(value: number | null): number {
    if (value == null) return 0;
    return (Math.abs(value) / this.maxAbsReturn()) * 100;
  }

  barClass(value: number | null): string {
    if (value == null) return '';
    return value >= 0 ? 'bar--positive' : 'bar--negative';
  }
}
