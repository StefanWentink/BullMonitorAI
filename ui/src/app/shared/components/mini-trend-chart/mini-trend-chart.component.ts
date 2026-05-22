import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';

export interface MiniTrendSeries {
  label: string;
  color: string;
  values: (number | null)[];
}

export interface MiniTrendInput {
  dates: string[];
  series: MiniTrendSeries[];
}

interface PathData {
  d: string;
  color: string;
  label: string;
}

const W = 220, H = 56, PL = 4, PR = 4, PT = 4, PB = 4;
const CW = W - PL - PR, CH = H - PT - PB;

@Component({
  selector: 'bm-mini-trend-chart',
  standalone: true,
  imports: [MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (paths().length > 0) {
      <svg [attr.viewBox]="'0 0 ' + svgW + ' ' + svgH" class="mtc-svg" preserveAspectRatio="none">
        @for (p of paths(); track p.label) {
          <path [attr.d]="p.d" [attr.stroke]="p.color" stroke-width="1.5"
                fill="none" stroke-linejoin="round" stroke-linecap="round"/>
        }
      </svg>
      <div class="mtc-legend">
        @for (p of paths(); track p.label) {
          <span class="mtc-legend-item" [style.color]="p.color">{{ p.label }}</span>
        }
      </div>
    } @else {
      <div class="mtc-empty">—</div>
    }
  `,
  styles: [`
    :host { display: block; }
    .mtc-svg { width: 100%; height: 48px; display: block; }
    .mtc-legend { display: flex; gap: 0.5rem; flex-wrap: wrap; padding-top: 2px; }
    .mtc-legend-item { font-size: 0.6rem; font-weight: 500; opacity: 0.8; }
    .mtc-empty { font-size: 0.7rem; color: #546e7a; text-align: center; padding: 8px 0; }
  `],
})
export class MiniTrendChartComponent {
  readonly data = input.required<MiniTrendInput>();

  readonly svgW = W;
  readonly svgH = H;

  readonly paths = computed<PathData[]>(() => {
    const { dates, series } = this.data();
    if (dates.length < 2 || series.length === 0) return [];

    // Find global min/max across all series for consistent Y scaling
    let min = Infinity, max = -Infinity;
    for (const s of series) {
      for (const v of s.values) {
        if (v != null) {
          if (v < min) min = v;
          if (v > max) max = v;
        }
      }
    }
    if (min === Infinity) return [];
    const range = max - min || 1;
    const n = dates.length;

    return series
      .filter(s => s.values.some(v => v != null))
      .map(s => {
        const points = s.values
          .map((v, i) => v != null ? { x: PL + (i / (n - 1)) * CW, y: PT + CH - ((v - min) / range) * CH } : null)
          .filter((p): p is { x: number; y: number } => p != null);

        if (points.length < 2) return null;

        let d = `M${points[0].x.toFixed(1)},${points[0].y.toFixed(1)}`;
        for (let i = 1; i < points.length; i++) {
          const cx = (points[i - 1].x + points[i].x) / 2;
          d += ` C${cx.toFixed(1)},${points[i-1].y.toFixed(1)} ${cx.toFixed(1)},${points[i].y.toFixed(1)} ${points[i].x.toFixed(1)},${points[i].y.toFixed(1)}`;
        }

        return { d, color: s.color, label: s.label };
      })
      .filter((p): p is PathData => p != null);
  });
}
