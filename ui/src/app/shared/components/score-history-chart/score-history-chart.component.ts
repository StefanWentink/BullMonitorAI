import { Component, computed, input, signal } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreHistoryPoint } from '../../../core/models/stock-detail.model';

// ── Layout ────────────────────────────────────────────────────────────────────
const L = 40, R = 52, T = 16, B = 36;
const W = 700, CH = 180;
const SVG_H = T + CH + B;
const CARD_W = 152;

// ── Series definition ─────────────────────────────────────────────────────────
interface SeriesDef { key: keyof ScoreHistoryPoint; label: string; color: string; strokeWidth: number; }
const SERIES: SeriesDef[] = [
  { key: 'overallScore',     label: 'Overall',     color: '#80deea', strokeWidth: 2.5  },
  { key: 'momentumScore',    label: 'Momentum',    color: '#ffd740', strokeWidth: 1.75 },
  { key: 'fundamentalScore', label: 'Fundamental', color: '#69f0ae', strokeWidth: 1.75 },
  { key: 'growthScore',      label: 'Growth',      color: '#ce93d8', strokeWidth: 1.75 },
];

// ── Internal types ────────────────────────────────────────────────────────────
interface LinePoint { x: number; y: number; value: number; date: string; }
interface LineSeries {
  label: string; color: string; strokeWidth: number;
  pathD: string; areaD: string;
  dots: LinePoint[]; lastDot: LinePoint | null;
}
interface YGridLine { y: number; label: string; }
interface XLabel   { x: number; label: string; }
interface ChartData { series: LineSeries[]; gridLines: YGridLine[]; xLabels: XLabel[]; }

@Component({
  selector: 'bm-score-history-chart',
  standalone: true,
  imports: [MatTooltipModule],
  templateUrl: './score-history-chart.component.html',
  styleUrl: './score-history-chart.component.scss',
})
export class ScoreHistoryChartComponent {
  readonly points = input.required<ScoreHistoryPoint[]>();

  readonly svgWidth    = W;
  readonly svgHeight   = SVG_H;
  readonly series      = SERIES;
  readonly zoneY70     = T + CH * (1 - 70 / 100);
  readonly zoneY40     = T + CH * (1 - 40 / 100);
  readonly chartLeft   = L;
  readonly chartRight  = W - R;
  readonly chartBottom = T + CH;

  // ── Crosshair interaction ─────────────────────────────────────────────────
  readonly hoveredIndex = signal<number | null>(null);
  readonly hoveredX     = signal<number>(0);

  onSvgMouseMove(event: MouseEvent): void {
    const svg  = event.currentTarget as SVGSVGElement;
    const rect = svg.getBoundingClientRect();
    const svgX = (event.clientX - rect.left) * (W / rect.width);
    const pts  = this.points();
    if (pts.length < 2) return;
    const cw  = W - L - R;
    const idx = Math.round(Math.max(0, Math.min(pts.length - 1, (svgX - L) / cw * (pts.length - 1))));
    this.hoveredIndex.set(idx);
    this.hoveredX.set(L + (cw * idx) / (pts.length - 1));
  }

  onSvgMouseLeave(): void { this.hoveredIndex.set(null); }

  readonly hoveredData = computed(() => {
    const idx = this.hoveredIndex();
    const pts = this.points();
    if (idx === null || idx < 0 || idx >= pts.length) return null;
    const p = pts[idx];
    return {
      date:   shortDate(p.date),
      values: SERIES.map(s => ({ label: s.label, color: s.color, value: p[s.key] as number | null })),
    };
  });

  readonly crosshairCardX = computed(() => {
    const x = this.hoveredX();
    return x > W / 2 ? x - 12 - CARD_W : x + 12;
  });

  readonly overallDelta = computed(() => {
    const pts = this.points();
    if (pts.length < 2) return null;
    const first = pts.find(p => p.overallScore != null)?.overallScore ?? null;
    const last  = [...pts].reverse().find(p => p.overallScore != null)?.overallScore ?? null;
    if (first == null || last == null) return null;
    return last - first;
  });

  readonly deltaStr = computed(() => {
    const d = this.overallDelta();
    if (d == null) return null;
    const sign = d > 0 ? '+' : '';
    return `${sign}${d.toFixed(1)} pts`;
  });

  readonly deltaClass = computed(() => {
    const d = this.overallDelta();
    if (d == null) return '';
    return d > 1 ? 'delta-up' : d < -1 ? 'delta-down' : 'delta-flat';
  });

  readonly chartData = computed<ChartData>(() => {
    const pts = this.points();
    if (pts.length < 2) return { series: [], gridLines: [], xLabels: [] };

    const cw  = W - L - R;
    const n   = pts.length;
    const xOf = (i: number) => L + (cw * i) / (n - 1);
    const yOf = (v: number) => T + CH * (1 - v / 100);
    const bottom = T + CH;

    const gridLines: YGridLine[] = [0, 20, 40, 60, 80, 100].map(v => ({ y: yOf(v), label: String(v) }));

    const xStep  = Math.max(1, Math.floor(n / 7));
    const xLabels: XLabel[] = pts
      .filter((_, i) => i === 0 || i === n - 1 || i % xStep === 0)
      .map(p => ({ x: xOf(pts.indexOf(p)), label: shortDate(p.date) }));

    const lineSeries: LineSeries[] = SERIES.map(s => {
      const dots: LinePoint[] = pts
        .map((p, i) => {
          const v = p[s.key] as number | null;
          return v != null ? { x: xOf(i), y: yOf(v), value: v, date: p.date } : null;
        })
        .filter((d): d is LinePoint => d !== null);

      const pathD = smoothPath(dots);
      const areaD = dots.length > 1
        ? `${pathD} L${f(dots[dots.length - 1].x)},${bottom} L${f(dots[0].x)},${bottom} Z`
        : '';
      return { label: s.label, color: s.color, strokeWidth: s.strokeWidth, pathD, areaD, dots, lastDot: dots.at(-1) ?? null };
    });

    return { series: lineSeries, gridLines, xLabels };
  });

  dotTooltip(label: string, pt: LinePoint): string {
    return `${label}: ${pt.value.toFixed(1)} (${pt.date})`;
  }
}

function f(n: number): string { return n.toFixed(1); }

/** Catmull-Rom → cubic bezier conversion, tension 0–1. */
function smoothPath(pts: { x: number; y: number }[], tension = 0.25): string {
  if (pts.length === 0) return '';
  if (pts.length === 1) return `M${f(pts[0].x)},${f(pts[0].y)}`;
  let d = `M${f(pts[0].x)},${f(pts[0].y)}`;
  for (let i = 0; i < pts.length - 1; i++) {
    const p0 = pts[Math.max(0, i - 1)];
    const p1 = pts[i];
    const p2 = pts[i + 1];
    const p3 = pts[Math.min(pts.length - 1, i + 2)];
    const c1x = p1.x + (p2.x - p0.x) * tension;
    const c1y = p1.y + (p2.y - p0.y) * tension;
    const c2x = p2.x - (p3.x - p1.x) * tension;
    const c2y = p2.y - (p3.y - p1.y) * tension;
    d += ` C${f(c1x)},${f(c1y)} ${f(c2x)},${f(c2y)} ${f(p2.x)},${f(p2.y)}`;
  }
  return d;
}

function shortDate(iso: string): string {
  return new Date(iso).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
}
