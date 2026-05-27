import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MiniTrendInput } from '../mini-trend-chart/mini-trend-chart.component';

interface BarGroup {
  x: number;
  w: number;
  segments: { y: number; h: number; color: string; label: string; value: number }[];
  total: number;
  dateLabel: string;
}

const W = 280, H = 100, PL = 24, PR = 4, PT = 4, PB = 16;
const CW = W - PL - PR, CH = H - PT - PB;

@Component({
  selector: 'bm-mini-bar-chart',
  standalone: true,
  imports: [MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (barGroups().length > 0) {
      <svg [attr.viewBox]="'0 0 ' + svgW + ' ' + svgH" class="mbc-svg" preserveAspectRatio="none">
        <!-- Y grid -->
        @for (g of yGrid(); track g.y) {
          <line [attr.x1]="pl" [attr.x2]="svgW - 4" [attr.y1]="g.y" [attr.y2]="g.y"
                stroke="rgba(255,255,255,.06)" stroke-width="0.5"/>
          <text [attr.x]="pl - 3" [attr.y]="g.y + 3" text-anchor="end"
                fill="rgba(255,255,255,.35)" font-size="8">{{ g.label }}</text>
        }
        <!-- Bars -->
        @for (bg of barGroups(); track bg.x; let i = $index) {
          <g [matTooltip]="barTooltip(bg)">
            @for (seg of bg.segments; track seg.color) {
              @if (seg.h > 0) {
                <rect [attr.x]="bg.x" [attr.y]="seg.y" [attr.width]="bg.w" [attr.height]="seg.h"
                      [attr.fill]="seg.color" rx="1"/>
              }
            }
          </g>
          <!-- X label every 3rd bar -->
          @if (i % 3 === 0 || i === barGroups().length - 1) {
            <text [attr.x]="bg.x + bg.w / 2" [attr.y]="svgH - 2" text-anchor="middle"
                  fill="rgba(255,255,255,.3)" font-size="7">{{ bg.dateLabel }}</text>
          }
        }
      </svg>
      <div class="mbc-legend">
        @for (s of data().series; track s.label) {
          <span class="mbc-legend-item">
            <span class="mbc-swatch" [style.background]="s.color"></span>
            {{ s.label }}
          </span>
        }
      </div>
    } @else {
      <div class="mbc-empty">—</div>
    }
  `,
  styles: [`
    :host { display: block; }
    .mbc-svg { width: 100%; height: 90px; display: block; overflow: visible; }
    .mbc-legend { display: flex; gap: 0.6rem; flex-wrap: wrap; padding-top: 3px; }
    .mbc-legend-item { font-size: 0.6rem; font-weight: 500; color: rgba(255,255,255,.6); display: flex; align-items: center; gap: 3px; }
    .mbc-swatch { width: 8px; height: 8px; border-radius: 2px; display: inline-block; }
    .mbc-empty { font-size: 0.7rem; color: #546e7a; text-align: center; padding: 8px 0; }
  `],
})
export class MiniBarChartComponent {
  readonly data = input.required<MiniTrendInput>();

  readonly svgW = W;
  readonly svgH = H;
  readonly pl = PL;

  readonly barGroups = computed<BarGroup[]>(() => {
    const { dates, series } = this.data();
    if (dates.length === 0 || series.length === 0) return [];

    const n = dates.length;
    // Find max total per bar
    let maxTotal = 0;
    for (let i = 0; i < n; i++) {
      let total = 0;
      for (const s of series) {
        total += s.values[i] ?? 0;
      }
      if (total > maxTotal) maxTotal = total;
    }
    if (maxTotal === 0) maxTotal = 1;

    const gap = CW / n;
    const bw = Math.max(4, Math.floor(gap * 0.7));

    return dates.map((d, i) => {
      const cx = PL + gap * i + gap / 2;
      let total = 0;
      for (const s of series) total += s.values[i] ?? 0;

      // Stack bottom-up in series order (Buy at top, Sell at bottom)
      const segments: BarGroup['segments'] = [];
      let yBottom = PT + CH;
      for (let si = series.length - 1; si >= 0; si--) {
        const v = series[si].values[i] ?? 0;
        const h = (v / maxTotal) * CH;
        segments.unshift({ y: yBottom - h, h, color: series[si].color, label: series[si].label, value: v });
        yBottom -= h;
      }

      const date = new Date(d);
      const dateLabel = date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
      return { x: cx - bw / 2, w: bw, segments, total, dateLabel };
    });
  });

  readonly yGrid = computed(() => {
    const { dates, series } = this.data();
    if (dates.length === 0) return [];
    let maxTotal = 0;
    for (let i = 0; i < dates.length; i++) {
      let total = 0;
      for (const s of series) total += s.values[i] ?? 0;
      if (total > maxTotal) maxTotal = total;
    }
    if (maxTotal === 0) return [];
    const step = Math.ceil(maxTotal / 3);
    const lines: { y: number; label: string }[] = [];
    for (let v = step; v <= maxTotal; v += step) {
      lines.push({ y: PT + CH - (v / maxTotal) * CH, label: String(v) });
    }
    return lines;
  });

  barTooltip(bg: BarGroup): string {
    return bg.segments.map(s => `${s.label}: ${s.value}`).join(' · ') + ` (total: ${bg.total})`;
  }
}
