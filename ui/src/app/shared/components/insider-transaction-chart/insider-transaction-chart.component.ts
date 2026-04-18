import { Component, computed, input } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { InsiderTransactionPoint } from '../../../core/models/stock-detail.model';

const L = 52, R = 8, T = 12, B = 52;
const W = 520, CH = 160;
const SVG_H = T + CH + B;

interface WeekBar { x: number; w: number; label: string; netShares: number; barY: number; barH: number; isBuy: boolean; tooltip: string; }
interface GridLine { y: number; label: string; }

@Component({
  selector: 'bm-insider-transaction-chart',
  standalone: true,
  imports: [MatTooltipModule],
  templateUrl: './insider-transaction-chart.component.html',
  styleUrl: './insider-transaction-chart.component.scss',
})
export class InsiderTransactionChartComponent {
  readonly transactions = input.required<InsiderTransactionPoint[]>();

  readonly svgWidth  = W;
  readonly svgHeight = SVG_H;

  readonly chartData = computed<{ bars: WeekBar[]; gridLines: GridLine[]; zeroY: number }>(() => {
    const txs = this.transactions();
    if (txs.length === 0) return { bars: [], gridLines: [], zeroY: T + CH / 2 };

    // Group by ISO week
    const weekMap = new Map<string, { buy: number; sell: number; names: string[] }>();
    for (const tx of txs) {
      const d = new Date(tx.transactionDate);
      const dow = d.getDay() === 0 ? 6 : d.getDay() - 1;
      const mon = new Date(d); mon.setDate(d.getDate() - dow);
      const key = mon.toISOString().slice(0, 10);
      if (!weekMap.has(key)) weekMap.set(key, { buy: 0, sell: 0, names: [] });
      const w = weekMap.get(key)!;
      const shares = tx.sharesAmount ?? 0;
      const isBuy  = /^(buy|Buy|acquisition|autoBuy)$/.test(tx.transactionType);
      if (isBuy) w.buy += Math.max(shares, 1);   // count at minimum 1 so zero-share buys are visible
      else       w.sell += Math.max(shares, 1);
      if (tx.insiderName && !w.names.includes(tx.insiderName)) w.names.push(tx.insiderName);
    }

    const entries = [...weekMap.entries()]
      .sort((a, b) => a[0].localeCompare(b[0]))
      .map(([key, v]) => ({ key, net: v.buy - v.sell, buy: v.buy, sell: v.sell, names: v.names }));

    const maxAbs = Math.max(...entries.map(e => Math.abs(e.net)), 1);
    const n = entries.length;
    const cw = W - L - R;
    const gap = cw / n;
    const bw = Math.max(6, Math.floor(gap * 0.65));
    const zeroY = T + CH / 2;
    const halfH = CH / 2;

    const bars: WeekBar[] = entries.map((e, i) => {
      const cx = L + gap * i + gap / 2;
      const frac = e.net / maxAbs;
      const barH = Math.abs(frac) * halfH;
      const barY = e.net >= 0 ? zeroY - barH : zeroY;
      const date = new Date(e.key);
      const label = date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
      const tooltip = `Week of ${label}\nNet: ${e.net >= 0 ? '+' : ''}${(e.net / 1000).toFixed(0)}K shares\nBuys: ${(e.buy / 1000).toFixed(0)}K  Sells: ${(e.sell / 1000).toFixed(0)}K\n${e.names.join(', ')}`;
      return { x: cx - bw / 2, w: bw, label, netShares: e.net, barY, barH, isBuy: e.net >= 0, tooltip };
    });

    // Y grid lines
    const step = Math.ceil(maxAbs / 2 / 1000) * 1000 || 1;
    const gridLines: GridLine[] = [];
    for (let v = step; v <= maxAbs; v += step) {
      gridLines.push({ y: zeroY - (v / maxAbs) * halfH, label: `+${(v / 1000).toFixed(0)}K` });
      gridLines.push({ y: zeroY + (v / maxAbs) * halfH, label: `-${(v / 1000).toFixed(0)}K` });
    }

    return { bars, gridLines, zeroY };
  });
}
