import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { AnalystRating } from '../../../core/models/stock-detail.model';

interface PtPoint { weekKey: string; simplePt: number; weightedPt: number; }
interface GridLine { y: number; label: string; }
interface XLabel   { x: number; label: string; }

// SVG layout (values baked in template: W=720, H=200, L=60, R=16, T=16)
const W = 720, H = 200, L = 60, R = 16, T = 16;
const CW = W - L - R;        // 644
const BOTTOM = T + H;         // 216

function ptY(price: number, minP: number, range: number): number {
  if (range === 0) return T + H / 2;
  return BOTTOM - ((price - minP) / range) * H;
}

function smoothPath(pts: { x: number; y: number }[]): string {
  if (pts.length < 2) return pts.length === 1 ? 'M' + pts[0].x + ',' + pts[0].y : '';
  let d = 'M' + pts[0].x + ',' + pts[0].y;
  for (let i = 1; i < pts.length; i++) {
    const p = pts[i - 1], c = pts[i];
    const cx = (p.x + c.x) / 2;
    d += ' C' + cx + ',' + p.y + ' ' + cx + ',' + c.y + ' ' + c.x + ',' + c.y;
  }
  return d;
}

function analystWeight(r: AnalystRating, today: Date): number {
  const sr = r.analystSuccessRate ?? 0.5;
  const ret = r.analystAvgReturn ?? 0;
  const ms = today.getTime() - new Date(r.ratingDate).getTime();
  const monthsOld = ms / (1000 * 60 * 60 * 24 * 30.44);
  return Math.pow(sr, 1.5) * (1 + Math.max(ret, 0)) * Math.exp(-monthsOld / 6);
}

@Component({
  selector: 'bm-analyst-pt-chart',
  standalone: true,
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './analyst-pt-chart.component.html',
  styleUrl: './analyst-pt-chart.component.scss',
})
export class AnalystPtChartComponent {
  readonly ratings   = input<AnalystRating[]>([]);
  readonly price     = input<number | null>(null);

  readonly svgWidth  = W;
  readonly svgHeight = T + H + 20; // 236

  readonly hasData = computed(() => this.series().length >= 2);

  private readonly series = computed<PtPoint[]>(() => {
    const today = new Date();
    const rs = this.ratings().filter(r => r.priceTarget != null && r.ratingDate);
    if (rs.length === 0) return [];

    // Group into ISO-week buckets (cumulative consensus: use all ratings up to that week)
    const sorted = [...rs].sort((a, b) => a.ratingDate.localeCompare(b.ratingDate));
    const weekOf = (d: string) => {
      const dt = new Date(d);
      dt.setHours(0, 0, 0, 0);
      dt.setDate(dt.getDate() - dt.getDay()); // Sunday
      return dt.toISOString().slice(0, 10);
    };

    const weeks = [...new Set(sorted.map(r => weekOf(r.ratingDate)))].sort();
    return weeks.map(wk => {
      const available = sorted.filter(r => weekOf(r.ratingDate) <= wk && r.priceTarget != null);
      if (available.length === 0) return null;

      const simple = available.reduce((s, r) => s + r.priceTarget!, 0) / available.length;
      const totalW = available.reduce((s, r) => s + analystWeight(r, today), 0);
      const weighted = totalW > 0
        ? available.reduce((s, r) => s + r.priceTarget! * analystWeight(r, today), 0) / totalW
        : simple;

      return { weekKey: wk, simplePt: simple, weightedPt: weighted };
    }).filter((p): p is PtPoint => p !== null);
  });

  private readonly priceRange = computed(() => {
    const pts = this.series();
    if (pts.length === 0) return { min: 0, range: 1 };
    const p = this.price();
    const all = pts.flatMap(pt => [pt.simplePt, pt.weightedPt]);
    if (p != null) all.push(p);
    const mn = Math.min(...all) * 0.97;
    const mx = Math.max(...all) * 1.03;
    return { min: mn, range: mx - mn };
  });

  readonly gridLines = computed<GridLine[]>(() => {
    const { min, range } = this.priceRange();
    const max = min + range;
    const step = Math.ceil((max - min) / 5 / 10) * 10 || 1;
    const start = Math.floor(min / step) * step;
    const lines: GridLine[] = [];
    for (let v = start; v <= max + step; v += step) {
      lines.push({ y: ptY(v, min, range), label: String(Math.round(v)) });
    }
    return lines;
  });

  readonly simpleLine = computed(() => {
    const pts = this.series();
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    const n = pts.length;
    return smoothPath(pts.map((pt, i) => ({
      x: L + i * (CW / (n - 1)),
      y: ptY(pt.simplePt, min, range),
    })));
  });

  readonly weightedLine = computed(() => {
    const pts = this.series();
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    const n = pts.length;
    return smoothPath(pts.map((pt, i) => ({
      x: L + i * (CW / (n - 1)),
      y: ptY(pt.weightedPt, min, range),
    })));
  });

  readonly currentPriceY = computed<number | null>(() => {
    const p = this.price();
    if (p == null) return null;
    const { min, range } = this.priceRange();
    return ptY(p, min, range);
  });

  readonly xLabels = computed<XLabel[]>(() => {
    const pts = this.series();
    if (pts.length === 0) return [];
    const n = pts.length;
    const step7 = Math.max(1, Math.floor(n / 5));
    return pts
      .map((pt, i) => ({ pt, i }))
      .filter(({ i }) => i % step7 === 0 || i === n - 1)
      .map(({ pt, i }) => ({ x: L + i * (n > 1 ? CW / (n - 1) : 0), label: pt.weekKey.slice(5) }));
  });
}