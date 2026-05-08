import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreHistoryPoint } from '../../../core/models/stock-detail.model';

const W = 90, H = 28, PAD = 2;

function slopeColor(points: ScoreHistoryPoint[]): string {
  const valid = points.filter(p => p.convictionScore != null);
  if (valid.length < 4) return '#78909c';
  const first = valid[0].convictionScore!;
  const last  = valid[valid.length - 1].convictionScore!;
  const delta = last - first;
  if (delta >  3) return '#69f0ae';
  if (delta < -3) return '#ef5350';
  return '#78909c';
}

function buildPath(points: ScoreHistoryPoint[]): string {
  const valid = points.filter(p => p.convictionScore != null);
  if (valid.length < 2) return '';
  const scores = valid.map(p => p.convictionScore!);
  const min = Math.min(...scores);
  const max = Math.max(...scores);
  const range = max - min || 1;
  const xStep = (W - PAD * 2) / (valid.length - 1);
  return valid
    .map((p, i) => {
      const x = PAD + i * xStep;
      const y = PAD + H - PAD * 2 - ((p.convictionScore! - min) / range) * (H - PAD * 2);
      return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`;
    })
    .join(' ');
}

@Component({
  selector: 'bm-score-sparkline',
  standalone: true,
  imports: [MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (path()) {
      <svg [attr.width]="w" [attr.height]="h" class="sparkline"
           [matTooltip]="tooltip()" matTooltipPosition="above">
        <path [attr.d]="path()" fill="none"
              [attr.stroke]="color()" stroke-width="1.5"
              stroke-linecap="round" stroke-linejoin="round" />
      </svg>
    } @else {
      <span class="spark-empty">–</span>
    }
  `,
  styles: [`
    :host { display: inline-flex; align-items: center; }
    .sparkline { display: block; }
    .spark-empty { color: #546e7a; font-size: 11px; }
  `],
})
export class ScoreSparklineComponent {
  readonly points = input<ScoreHistoryPoint[]>([]);

  protected readonly w = W;
  protected readonly h = H;

  protected readonly color   = computed(() => slopeColor(this.points()));
  protected readonly path    = computed(() => buildPath(this.points()));
  protected readonly tooltip = computed(() => {
    const valid = this.points().filter(p => p.convictionScore != null);
    if (valid.length < 2) return 'Insufficient history';
    const first = valid[0].convictionScore!;
    const last  = valid[valid.length - 1].convictionScore!;
    const delta = last - first;
    const sign  = delta > 0 ? '▲' : delta < 0 ? '▼' : '→';
    return `${valid.length}d history · ${first.toFixed(0)} → ${last.toFixed(0)} (${sign} ${Math.abs(delta).toFixed(1)} pts)`;
  });
}
