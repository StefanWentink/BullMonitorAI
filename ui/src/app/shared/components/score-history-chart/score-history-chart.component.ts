import { Component, input, computed, signal, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreHistoryPoint } from '../../../core/models/stock-detail.model';

interface SeriesMeta { key: string; label: string; color: string; strokeWidth: number; }
interface Dot        { x: number; y: number; value: number; date: string; }
interface Series     { label: string; color: string; strokeWidth: number; pathD: string; areaD: string; dots: Dot[]; lastDot: Dot | null; }
interface GridLine   { y: number; label: string; }
interface XLabel     { x: number; label: string; }
interface ChartData  { series: Series[]; gridLines: GridLine[]; xLabels: XLabel[]; }
interface HoverRow   { label: string; color: string; value: number | null; }
interface HoverData  { date: string; values: HoverRow[]; }

const W = 700, H = 200, L = 52, R = 52, T = 16, B = 16;
const CHART_LEFT  = L;
const CHART_RIGHT = W - R;
const CHART_CW    = CHART_RIGHT - CHART_LEFT;
const CHART_TOP   = T;
const CHART_BOTTOM = T + H;
const SVG_H       = T + H + B;

function scoreY(score: number): number {
  return CHART_TOP + H - (Math.min(Math.max(score, 0), 100) / 100) * H;
}

function smoothPath(dots: Dot[]): string {
  if (dots.length < 2) return dots.length === 1 ? `M${dots[0].x},${dots[0].y}` : '';
  let d = `M${dots[0].x},${dots[0].y}`;
  for (let i = 1; i < dots.length; i++) {
    const p = dots[i - 1], c = dots[i];
    const cx = (p.x + c.x) / 2;
    d += ` C${cx},${p.y} ${cx},${c.y} ${c.x},${c.y}`;
  }
  return d;
}

function areaPath(dots: Dot[]): string {
  if (dots.length < 2) return '';
  const line = smoothPath(dots);
  return `${line} L${dots[dots.length - 1].x},${CHART_BOTTOM} L${dots[0].x},${CHART_BOTTOM} Z`;
}

@Component({
  selector: 'bm-score-history-chart',
  standalone: true,
  imports: [CommonModule, MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './score-history-chart.component.html',
  styleUrl: './score-history-chart.component.scss',
})
export class ScoreHistoryChartComponent {
  readonly points = input<ScoreHistoryPoint[]>([]);

  readonly svgWidth  = W;
  readonly svgHeight = SVG_H;
  readonly chartLeft   = CHART_LEFT;
  readonly chartRight  = CHART_RIGHT;
  readonly chartBottom = CHART_BOTTOM;
  readonly zoneY70     = scoreY(70);
  readonly zoneY40     = scoreY(40);

  readonly hoveredIndex = signal<number | null>(null);
  readonly hiddenSeries = signal<Set<string>>(new Set());

  readonly allSeries = computed<SeriesMeta[]>(() => {
    const pts = this.points();
    const pillarColors = ['#69f0ae', '#ffd740', '#ce93d8', '#ff8a65', '#80deea', '#ff80ab'];
    const base: SeriesMeta[] = [
      { key: 'finalScore', label: 'Final Score', color: '#e040fb', strokeWidth: 2.5 },
    ];
    // Derive pillar series from first data point that has pillars
    const sample = pts.find(p => p.pillars?.length);
    if (sample) {
      sample.pillars.forEach((pillar, i) => {
        base.push({ key: `pillar_${pillar.name}`, label: pillar.label, color: pillarColors[i % pillarColors.length], strokeWidth: 1.5 });
      });
    }
    return base;
  });

  readonly series = computed(() =>
    this.allSeries().filter(s => !this.hiddenSeries().has(s.key))
  );

  toggleSeries(key: string): void {
    const current = new Set(this.hiddenSeries());
    if (current.has(key)) current.delete(key);
    else current.add(key);
    this.hiddenSeries.set(current);
  }

  isSeriesVisible(key: string): boolean {
    return !this.hiddenSeries().has(key);
  }

  /** True when no pillar values exist in the history — signals a backfill is needed. */
  readonly needsBackfill = computed(() => {
    const pts = this.points();
    return pts.length > 0 && !pts.some(p => p.pillars?.some(pl => pl.score != null));
  });

  readonly chartData = computed<ChartData>(() => {
    const pts = [...this.points()].sort((a, b) => a.date.localeCompare(b.date));
    const n = pts.length;
    if (n === 0) return { series: [], gridLines: this._gridLines(), xLabels: [] };

    const step = n > 1 ? CHART_CW / (n - 1) : 0;

    const builtSeries: Series[] = this.series().map(s => {
      const dots: Dot[] = pts
        .map((p, i) => {
          let v: number | null;
          if (s.key === 'finalScore') {
            v = p.finalScore;
          } else if (s.key.startsWith('pillar_')) {
            const pillarName = s.key.substring(7);
            v = p.pillars?.find(pl => pl.name === pillarName)?.score ?? null;
          } else {
            v = null;
          }
          return v != null
            ? { x: CHART_LEFT + i * step, y: scoreY(v), value: v, date: p.date }
            : null;
        })
        .filter((d): d is Dot => d !== null);
      const lastDot = dots.length ? dots[dots.length - 1] : null;
      return {
        label: s.label, color: s.color, strokeWidth: s.strokeWidth,
        pathD: smoothPath(dots), areaD: areaPath(dots),
        dots, lastDot,
      };
    });

    const step7 = Math.max(1, Math.floor(n / 6));
    const xLabels: XLabel[] = pts
      .map((p, i) => ({ p, i }))
      .filter(({ i }) => i % step7 === 0 || i === n - 1)
      .map(({ p, i }) => ({ x: CHART_LEFT + i * step, label: p.date.slice(5) }));

    return { series: builtSeries, gridLines: this._gridLines(), xLabels };
  });

  readonly scoreDelta = computed<number | null>(() => {
    const pts = [...this.points()].sort((a, b) => a.date.localeCompare(b.date));
    if (pts.length < 2) return null;
    const first = pts[0].finalScore, last = pts[pts.length - 1].finalScore;
    return (first != null && last != null) ? last - first : null;
  });

  readonly deltaStr = computed(() => {
    const d = this.scoreDelta();
    if (d == null) return '';
    return (d > 0 ? '+' : '') + d.toFixed(1) + ' pts';
  });

  readonly deltaClass = computed(() => {
    const d = this.scoreDelta();
    if (d == null || Math.abs(d) <= 1) return 'neutral';
    return d > 0 ? 'up' : 'down';
  });

  readonly hoveredData = computed<HoverData | null>(() => {
    const idx = this.hoveredIndex();
    if (idx == null) return null;
    const pts = [...this.points()].sort((a, b) => a.date.localeCompare(b.date));
    const p = pts[idx];
    if (!p) return null;
    return {
      date: p.date.slice(0, 10),
      values: this.allSeries().map(s => {
        let value: number | null;
        if (s.key === 'finalScore') {
          value = p.finalScore;
        } else if (s.key.startsWith('pillar_')) {
          const pillarName = s.key.substring(7);
          value = p.pillars?.find(pl => pl.name === pillarName)?.score ?? null;
        } else {
          value = null;
        }
        return { label: s.label, color: s.color, value };
      }),
    };
  });

  readonly hoveredX = computed(() => {
    const idx = this.hoveredIndex();
    if (idx == null) return 0;
    const n = this.points().length;
    if (n < 2) return CHART_LEFT;
    return CHART_LEFT + idx * (CHART_CW / (n - 1));
  });

  readonly crosshairCardX = computed(() => {
    const x = this.hoveredX();
    return x + 160 > W ? x - 165 : x + 10;
  });

  dotTooltip(label: string, dot: Dot): string {
    return `${label}: ${dot.value.toFixed(1)}\n${dot.date.slice(0, 10)}`;
  }

  onSvgMouseMove(event: MouseEvent): void {
    const svg = event.currentTarget as SVGSVGElement;
    const rect = svg.getBoundingClientRect();
    const x = (event.clientX - rect.left) * (W / rect.width) - CHART_LEFT;
    const n = this.points().length;
    if (n < 1) return;
    const step = n > 1 ? CHART_CW / (n - 1) : 1;
    const idx = Math.round(x / step);
    this.hoveredIndex.set(Math.min(Math.max(idx, 0), n - 1));
  }

  onSvgMouseLeave(): void {
    this.hoveredIndex.set(null);
  }

  private _gridLines(): GridLine[] {
    return [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100].map(v => ({
      y: scoreY(v), label: String(v),
    }));
  }
}
