import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { AnalystRating } from '../../../core/models/stock-detail.model';

// ── Layout ────────────────────────────────────────────────────────────────────
const L = 60, R = 16, T = 16, W = 720, H = 200;
const CW = W - L - R;

// ── Weighting formula ─────────────────────────────────────────────────────────
// weight = successRate^1.5 × (1 + avgReturn) × exp(−monthsOld / 6)
// Falls back to 1.0 when quality metrics are absent (treated as an average analyst).
function analystWeight(r: AnalystRating, today: Date): number {
  const sr  = r.analystSuccessRate ?? 0.5;
  const ret = r.analystAvgReturn   ?? 0;
  const ageMs     = today.getTime() - new Date(r.ratingDate).getTime();
  const monthsOld = ageMs / (1000 * 60 * 60 * 24 * 30.44);
  return Math.pow(sr, 1.5) * (1 + Math.max(ret, 0)) * Math.exp(-monthsOld / 6);
}

interface PtPoint {
  date: Date;
  simplePt: number;
  weightedPt: number;
}

interface GridLine { y: number; label: string; }

function niceRange(values: number[]): [number, number] {
  if (values.length === 0) return [0, 1];
  const lo = Math.min(...values);
  const hi = Math.max(...values);
  const pad = (hi - lo) * 0.08 || lo * 0.03 || 1;
  return [lo - pad, hi + pad];
}
function toY(v: number, lo: number, hi: number): number {
  return T + (1 - (v - lo) / (hi - lo)) * H;
}
function toX(i: number, n: number): number {
  return L + (n <= 1 ? CW / 2 : (i / (n - 1)) * CW);
}
function fmtDate(d: Date): string {
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
}

@Component({
  selector: 'bm-analyst-pt-chart',
  standalone: true,
  imports: [DecimalPipe],
  template: `
    @if (series().length > 1) {
      <svg [attr.viewBox]="'0 0 ' + ${W} + ' ' + ${H + 40}" class="chart">

        <!-- Grid lines -->
        @for (g of grid(); track g.y) {
          <line [attr.x1]="60" [attr.y1]="g.y" [attr.x2]="${W - R}" [attr.y2]="g.y"
                stroke="#2e2e2e" stroke-width="1"/>
          <text x="54" [attr.y]="g.y + 4" text-anchor="end" font-size="10" fill="#78909c">
            {{ g.label }}
          </text>
        }

        <!-- Axes -->
        <line x1="60" [attr.y1]="16" x2="60" [attr.y2]="${T + H}" stroke="#424242" stroke-width="1"/>
        <line x1="60" [attr.y1]="${T + H}" x2="${W - R}" [attr.y2]="${T + H}" stroke="#424242" stroke-width="1"/>

        <!-- Simple PT line -->
        <polyline
          [attr.points]="simpleLine()"
          fill="none" stroke="#b39ddb" stroke-width="1.5" stroke-dasharray="5,3" opacity="0.85"/>

        <!-- Weighted PT line -->
        <polyline
          [attr.points]="weightedLine()"
          fill="none" stroke="#80deea" stroke-width="2" opacity="0.95"/>

        <!-- Date labels (up to 6) -->
        @for (xl of xLabels(); track xl.x) {
          <text [attr.x]="xl.x" [attr.y]="${T + H + 18}" text-anchor="middle" font-size="10" fill="#78909c">
            {{ xl.label }}
          </text>
        }

        <!-- Legend -->
        <line x1="62" y1="10" x2="76" y2="10" stroke="#b39ddb" stroke-width="1.5" stroke-dasharray="5,3"/>
        <text x="80" y="14" font-size="9" fill="#78909c">All analysts (simple avg)</text>
        <line x1="230" y1="10" x2="244" y2="10" stroke="#80deea" stroke-width="2"/>
        <text x="248" y="14" font-size="9" fill="#78909c">Quality-weighted avg (success rate × return × recency)</text>
      </svg>
    } @else {
      <div class="no-data">Not enough analyst rating history to draw the PT trend.</div>
    }
  `,
  styles: [
    `:host { display: block; }`,
    `.chart { width: 100%; height: auto; display: block; }`,
    `.no-data { text-align: center; color: #78909c; padding: 2rem 0; font-size: 0.9rem; }`,
  ],
})
export class AnalystPtChartComponent {
  readonly ratings = input<AnalystRating[]>([]);

  readonly series = computed<PtPoint[]>(() => {
    const today = new Date();
    const raw = this.ratings().filter(r => r.priceTarget != null && r.priceTarget > 0);
    if (raw.length < 2) return [];

    // Group by calendar week (Sunday of the week)
    const byWeek = new Map<number, AnalystRating[]>();
    for (const r of raw) {
      const d = new Date(r.ratingDate);
      const weekKey = d.getFullYear() * 100 + Math.ceil((d.getMonth() * 30.44 + d.getDate()) / 7);
      const bucket  = byWeek.get(weekKey) ?? [];
      bucket.push(r);
      byWeek.set(weekKey, bucket);
    }

    // Build weekly cumulative: every week uses ALL ratings up to and including that week
    // (analyst consensus = snapshot of all active opinions at that date, not just new events)
    const weeks = Array.from(byWeek.keys()).sort((a, b) => a - b);
    const cumulative: AnalystRating[] = [];
    const points: PtPoint[] = [];

    for (const wk of weeks) {
      const batch = byWeek.get(wk)!;
      cumulative.push(...batch);

      // Simple: unweighted mean of all PTs accumulated so far
      const pts = cumulative.map(r => r.priceTarget!);
      const simplePt = pts.reduce((s, v) => s + v, 0) / pts.length;

      // Weighted: quality-weighted mean (recency weight uses latest date of week)
      const latestDate = batch.reduce((best, r) =>
        new Date(r.ratingDate) > new Date(best.ratingDate) ? r : best
      ).ratingDate;
      const refDate = new Date(latestDate);

      const totalW = cumulative.reduce((s, r) => s + analystWeight(r, today), 0);
      const weightedPt = totalW > 0
        ? cumulative.reduce((s, r) => s + r.priceTarget! * analystWeight(r, today), 0) / totalW
        : simplePt;

      points.push({ date: refDate, simplePt, weightedPt });
    }

    return points;
  });

  readonly grid = computed<GridLine[]>(() => {
    const s = this.series();
    if (s.length === 0) return [];
    const [lo, hi] = niceRange([...s.map(p => p.simplePt), ...s.map(p => p.weightedPt)]);
    return Array.from({ length: 5 }, (_, i) => {
      const frac = i / 4;
      return {
        y:     +(T + (1 - frac) * H).toFixed(1),
        label: '$' + (lo + frac * (hi - lo)).toFixed(2),
      };
    });
  });

  readonly simpleLine = computed<string>(() => {
    const s = this.series();
    if (s.length === 0) return '';
    const [lo, hi] = niceRange([...s.map(p => p.simplePt), ...s.map(p => p.weightedPt)]);
    return s.map((p, i) => `${toX(i, s.length).toFixed(1)},${toY(p.simplePt, lo, hi).toFixed(1)}`).join(' ');
  });

  readonly weightedLine = computed<string>(() => {
    const s = this.series();
    if (s.length === 0) return '';
    const [lo, hi] = niceRange([...s.map(p => p.simplePt), ...s.map(p => p.weightedPt)]);
    return s.map((p, i) => `${toX(i, s.length).toFixed(1)},${toY(p.weightedPt, lo, hi).toFixed(1)}`).join(' ');
  });

  readonly xLabels = computed(() => {
    const s = this.series();
    if (s.length < 2) return [];
    const count = Math.min(6, s.length);
    return Array.from({ length: count }, (_, i) => {
      const idx = Math.round((i / Math.max(count - 1, 1)) * (s.length - 1));
      return { x: +toX(idx, s.length).toFixed(1), label: fmtDate(s[idx].date) };
    });
  });
}
