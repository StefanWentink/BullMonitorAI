import { Component, computed, input } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ConsensusHistoryPoint } from '../../../core/models/stock-detail.model';

const L = 40, R = 8, T = 12, B = 52;
const W = 520, CH = 160;
const SVG_H = T + CH + B;

interface WeekBar {
  x: number; w: number;
  strongBuyH: number; buyH: number; holdH: number; sellH: number; strongSellH: number;
  strongBuyY: number; buyY: number; holdY: number; sellY: number; strongSellY: number;
  total: number; label: string; weekLabel: string;
  strongBuyCount: number; buyCount: number; holdCount: number; sellCount: number; strongSellCount: number;
}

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

    const maxTotal = Math.max(...pts.map(p => p.strongBuyCount + p.buyCount + p.holdCount + p.sellCount + p.strongSellCount), 1);
    const n  = pts.length;
    const cw = W - L - R;
    const gap = cw / n;
    const bw  = Math.max(6, Math.floor(gap * 0.65));

    return pts.map((p, i) => {
      const total = p.strongBuyCount + p.buyCount + p.holdCount + p.sellCount + p.strongSellCount;
      const cx = L + gap * i + gap / 2;

      const strongBuyH  = (p.strongBuyCount  / maxTotal) * CH;
      const buyH  = (p.buyCount  / maxTotal) * CH;
      const holdH = (p.holdCount / maxTotal) * CH;
      const sellH = (p.sellCount / maxTotal) * CH;
      const strongSellH = (p.strongSellCount / maxTotal) * CH;

      // Stacked bottom-up: strongSell, sell, hold, buy, strongBuy
      const strongSellY = T + CH - strongSellH;
      const sellY = strongSellY - sellH;
      const holdY = sellY - holdH;
      const buyY  = holdY - buyH;
      const strongBuyY = buyY - strongBuyH;

      const date = new Date(p.weekStart);
      const label = date.toLocaleDateString('en-US', { month: 'short', year: '2-digit' });
      const weekLabel = date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });

      return { x: cx - bw / 2, w: bw, strongBuyH, buyH, holdH, sellH, strongSellH, strongBuyY, buyY, holdY, sellY, strongSellY, total, label, weekLabel, strongBuyCount: p.strongBuyCount, buyCount: p.buyCount, holdCount: p.holdCount, sellCount: p.sellCount, strongSellCount: p.strongSellCount };
    });
  });

  readonly yGridLines = computed(() => {
    const pts = this.points();
    if (pts.length === 0) return [];
    const maxTotal = Math.max(...pts.map(p => p.strongBuyCount + p.buyCount + p.holdCount + p.sellCount + p.strongSellCount), 1);
    const step = Math.ceil(maxTotal / 4);
    const lines: { y: number; label: string }[] = [];
    for (let v = step; v <= maxTotal; v += step) {
      lines.push({ y: T + CH - (v / maxTotal) * CH, label: String(v) });
    }
    return lines;
  });

  /** Show x-label only at the first bar of each new month. */
  isNewMonth(index: number): boolean {
    const b = this.bars();
    if (index < 0 || index >= b.length) return false;
    if (index === 0) return true;
    return b[index].label !== b[index - 1].label;
  }
}
