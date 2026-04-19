import { Component, computed, input } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ConsensusHistoryPoint } from '../../../core/models/stock-detail.model';

const L = 40, R = 8, T = 12, B = 52;
const W = 520, CH = 160;
const SVG_H = T + CH + B;

interface WeekBar { x: number; w: number; buyH: number; holdH: number; sellH: number; buyY: number; holdY: number; sellY: number; total: number; label: string; buyCount: number; holdCount: number; sellCount: number; }

@Component({
  selector: 'bm-analyst-consensus-chart',
  standalone: true,
  imports: [MatTooltipModule],
  templateUrl: './analyst-consensus-chart.component.html',
  styleUrl: './analyst-consensus-chart.component.scss',
})
export class AnalystConsensusChartComponent {
  readonly points = input.required<ConsensusHistoryPoint[]>();

  readonly svgWidth  = W;
  readonly svgHeight = SVG_H;

  readonly bars = computed<WeekBar[]>(() => {
    const pts = this.points();
    if (pts.length === 0) return [];

    const maxTotal = Math.max(...pts.map(p => p.buyCount + p.holdCount + p.sellCount), 1);
    const n  = pts.length;
    const cw = W - L - R;
    const gap = cw / n;
    const bw  = Math.max(6, Math.floor(gap * 0.65));

    return pts.map((p, i) => {
      const total = p.buyCount + p.holdCount + p.sellCount;
      const cx = L + gap * i + gap / 2;

      const buyH  = (p.buyCount  / maxTotal) * CH;
      const holdH = (p.holdCount / maxTotal) * CH;
      const sellH = (p.sellCount / maxTotal) * CH;

      // Stacked: sell at bottom, hold in middle, buy on top
      const sellY = T + CH - sellH;
      const holdY = sellY - holdH;
      const buyY  = holdY - buyH;

      const date = new Date(p.weekStart);
      const label = date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });

      return { x: cx - bw / 2, w: bw, buyH, holdH, sellH, buyY, holdY, sellY, total, label, buyCount: p.buyCount, holdCount: p.holdCount, sellCount: p.sellCount };
    });
  });

  readonly yGridLines = computed(() => {
    const pts = this.points();
    if (pts.length === 0) return [];
    const maxTotal = Math.max(...pts.map(p => p.buyCount + p.holdCount + p.sellCount), 1);
    const step = Math.ceil(maxTotal / 4);
    const lines: { y: number; label: string }[] = [];
    for (let v = step; v <= maxTotal; v += step) {
      lines.push({ y: T + CH - (v / maxTotal) * CH, label: String(v) });
    }
    return lines;
  });
}
