import { Component, computed, input } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { EarningsQuarter } from '../../../core/models/stock-detail.model';

// ── Layout constants ──────────────────────────────────────────────────────────
const L = 52, R = 16, T = 16, B = 36;
const W = 700, CH = 180;             // chart area height
const SVG_H = T + CH + B;            // 232

// ── Internal types ────────────────────────────────────────────────────────────
interface Bar { x: number; w: number; estimateY: number; estimateH: number; actualY: number; actualH: number; beat: boolean; hasData: boolean; isFuture: boolean; }
interface YGridLine { y: number; label: string; }
interface XLabel { x: number; label: string; }
interface ChartData { bars: Bar[]; gridLines: YGridLine[]; xLabels: XLabel[]; zeroY: number; }

@Component({
  selector: 'bm-eps-chart',
  standalone: true,
  imports: [DecimalPipe, PercentPipe, MatTooltipModule],
  templateUrl: './eps-chart.component.html',
  styleUrl: './eps-chart.component.scss',
})
export class EpsChartComponent {
  readonly quarters = input.required<EarningsQuarter[]>();

  readonly svgWidth  = W;
  readonly svgHeight = SVG_H;

  readonly chartData = computed<ChartData>(() => {
    const qs = this.quarters();
    if (qs.length === 0) return { bars: [], gridLines: [], xLabels: [], zeroY: T + CH / 2 };

    const cw = W - L - R;
    const n  = qs.length;
    const barW  = Math.max(8, Math.floor(cw / n * 0.45));
    const gap   = cw / n;

    // Collect all EPS values to build y-axis range
    const allVals: number[] = [];
    for (const q of qs) {
      if (q.epsEstimate != null) allVals.push(q.epsEstimate);
      if (q.epsActual   != null) allVals.push(q.epsActual);
    }
    if (allVals.length === 0) return { bars: [], gridLines: [], xLabels: [], zeroY: T + CH / 2 };

    const rawMin = Math.min(...allVals);
    const rawMax = Math.max(...allVals);
    const pad = Math.max(0.5, (rawMax - rawMin) * 0.2);
    const yMin = rawMin < 0 ? rawMin - pad : Math.min(0, rawMin - pad * 0.5);
    const yMax = rawMax + pad;
    const range = yMax - yMin || 1;

    const toY = (v: number) => T + CH * (1 - (v - yMin) / range);
    const zeroY = toY(0);

    // Grid lines (3-5 nice round values)
    const step = niceStep((yMax - yMin) / 4);
    const gridLines: YGridLine[] = [];
    for (let v = Math.ceil(yMin / step) * step; v <= yMax + step * 0.01; v = Math.round((v + step) * 1e8) / 1e8) {
      gridLines.push({ y: toY(v), label: v.toFixed(2) });
    }

    const bars: Bar[] = qs.map((q, i) => {
      const cx = L + gap * i + gap / 2;
      const hasData = q.epsEstimate != null || q.epsActual != null;

      const estY  = q.epsEstimate != null ? toY(Math.max(q.epsEstimate, 0)) : zeroY;
      const estH  = q.epsEstimate != null ? Math.abs(toY(0) - toY(q.epsEstimate)) : 0;
      const actY  = q.epsActual   != null ? toY(Math.max(q.epsActual, 0))   : zeroY;
      const actH  = q.epsActual   != null ? Math.abs(toY(0) - toY(q.epsActual))   : 0;
      const beat  = (q.epsSurprisePercent ?? 0) >= 0;

      return {
        x: cx - barW,
        w: barW,
        estimateY: estY,
        estimateH: estH,
        actualY:   actY,
        actualH:   actH,
        beat,
        hasData,
        isFuture: q.epsActual === null && q.reportedDate === null,
      };
    });

    const xLabels: XLabel[] = qs.map((q, i) => ({
      x: L + gap * i + gap / 2,
      label: `Q${q.fiscalQuarter}'${String(q.fiscalYear).slice(-2)}`,
    }));

    return { bars, gridLines, xLabels, zeroY };
  });

  tooltip(q: EarningsQuarter): string {
    const parts: string[] = [`Q${q.fiscalQuarter} ${q.fiscalYear}`];
    if (q.reportedDate) parts.push(`Reported: ${q.reportedDate}`);
    if (q.epsEstimate != null) parts.push(`EPS Est: $${q.epsEstimate.toFixed(2)}`);
    if (q.epsActual   != null) parts.push(`EPS Act: $${q.epsActual.toFixed(2)}`);
    if (q.epsSurprisePercent != null) {
      const pct = (q.epsSurprisePercent * 100).toFixed(1);
      parts.push(`Surprise: ${q.epsSurprisePercent >= 0 ? '+' : ''}${pct}%`);
    }
    return parts.join(' | ');
  }
}

function niceStep(raw: number): number {
  const magnitude = Math.pow(10, Math.floor(Math.log10(raw)));
  const normalised = raw / magnitude;
  const nice = normalised < 1.5 ? 1 : normalised < 3.5 ? 2 : normalised < 7.5 ? 5 : 10;
  return nice * magnitude;
}
