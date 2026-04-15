import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreHistoryPoint } from '../../../core/models/stock-detail.model';

// ── Layout ────────────────────────────────────────────────────────────────────
const L = 40, R = 16, T = 16, B = 36;
const W = 700, CH = 180;
const SVG_H = T + CH + B;

// ── Series definition ─────────────────────────────────────────────────────────
interface SeriesDef { key: keyof ScoreHistoryPoint; label: string; color: string; }
const SERIES: SeriesDef[] = [
  { key: 'overallScore',     label: 'Overall',     color: '#3f51b5' },
  { key: 'momentumScore',    label: 'Momentum',    color: '#ff9800' },
  { key: 'fundamentalScore', label: 'Fundamental', color: '#4caf50' },
  { key: 'growthScore',      label: 'Growth',      color: '#9c27b0' },
];

// ── Internal types ────────────────────────────────────────────────────────────
interface LinePoint { x: number; y: number; value: number; date: string; }
interface LineSeries { label: string; color: string; pointsStr: string; dots: LinePoint[]; }
interface YGridLine { y: number; label: string; }
interface XLabel { x: number; label: string; }
interface ChartData { series: LineSeries[]; gridLines: YGridLine[]; xLabels: XLabel[]; }

@Component({
  selector: 'bm-score-history-chart',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule],
  templateUrl: './score-history-chart.component.html',
  styleUrl: './score-history-chart.component.scss',
})
export class ScoreHistoryChartComponent {
  readonly points = input.required<ScoreHistoryPoint[]>();

  readonly svgWidth  = W;
  readonly svgHeight = SVG_H;
  readonly series    = SERIES;

  readonly chartData = computed<ChartData>(() => {
    const pts = this.points();
    if (pts.length < 2) return { series: [], gridLines: [], xLabels: [] };

    const cw = W - L - R;
    const n  = pts.length;
    const xOf = (i: number) => L + (cw * i) / (n - 1);
    const yOf = (v: number) => T + CH * (1 - v / 100);

    // Y grid: 0, 20, 40, 60, 80, 100
    const gridLines: YGridLine[] = [0, 20, 40, 60, 80, 100].map(v => ({
      y: yOf(v),
      label: v.toString(),
    }));

    // X labels: show at most 8 evenly spaced dates
    const xStep = Math.max(1, Math.floor(n / 8));
    const xLabels: XLabel[] = pts
      .filter((_, i) => i === 0 || i === n - 1 || i % xStep === 0)
      .map((p, _, arr) => {
        const i = pts.indexOf(p);
        return { x: xOf(i), label: shortDate(p.date) };
      });

    // One series per metric
    const lineSeries: LineSeries[] = SERIES.map(s => {
      const dots: LinePoint[] = pts
        .map((p, i) => {
          const v = p[s.key] as number | null;
          return v != null ? { x: xOf(i), y: yOf(v), value: v, date: p.date } : null;
        })
        .filter((d): d is LinePoint => d !== null);

      const pointsStr = dots.map(d => `${d.x.toFixed(1)},${d.y.toFixed(1)}`).join(' ');
      return { label: s.label, color: s.color, pointsStr, dots };
    });

    return { series: lineSeries, gridLines, xLabels };
  });

  dotTooltip(label: string, pt: LinePoint): string {
    return `${label}: ${pt.value.toFixed(1)} (${pt.date})`;
  }
}

function shortDate(iso: string): string {
  // "2025-04-07" → "7 Apr" or just keep month+day
  const d = new Date(iso);
  return d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
}
