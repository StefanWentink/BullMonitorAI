import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreDimension } from '../../../core/models/stock-detail.model';

const CX = 200, CY = 200;
const OUTER_WEIGHT_THRESHOLD = 1.5;
const OUTER_R  = 120;
const INNER_R  = 80;
const OUTER_LR = 165;
const INNER_LR = 118;
const OUTER_NR = 9;
const INNER_NR = 6;
const MIN_SCORE_R = 5; // minimum radius so score=0 nodes are still visible

function toRad(deg: number) { return deg * Math.PI / 180; }
function pt(cx: number, cy: number, r: number, deg: number) {
  return { x: cx + r * Math.cos(toRad(deg)), y: cy + r * Math.sin(toRad(deg)) };
}
function nodeColor(v: number | null): string {
  if (v == null) return '#546e7a';
  if (v >= 75)   return '#69f0ae';
  if (v >= 60)   return '#80deea';
  if (v >= 45)   return '#ffd740';
  if (v >= 30)   return '#ff6d00';
  return '#ef5350';
}
function labelAnchor(deg: number): string {
  const cos = Math.cos(toRad(deg));
  if (Math.abs(cos) < 0.15) return 'middle';
  return cos > 0 ? 'start' : 'end';
}

interface RingNode {
  dim: ScoreDimension;
  /** structural position — 100% reference marker */
  mx: number; my: number;
  /** score-scaled position — polygon vertex + score dot */
  sx: number; sy: number;
  /** label position */
  lx: number; ly: number;
  anchor: string;
  color: string; score: number | null; coverage: number;
  nodeR: number; isOuter: boolean;
}

@Component({
  selector: 'bm-ring-radar',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg viewBox="0 0 400 400" class="ring-radar-svg" xmlns="http://www.w3.org/2000/svg">
      <!-- Background reference rings (25 / 50 / 75 / 100% of OUTER_R) -->
      @for (r of bgRings; track r) {
        <circle [attr.cx]="cx" [attr.cy]="cy" [attr.r]="r" fill="none" stroke="#ffffff12" stroke-width="1" />
      }
      <!-- Bridge-tier reference ring (100% of INNER_R) -->
      <circle [attr.cx]="cx" [attr.cy]="cy" [attr.r]="innerRef" fill="none" stroke="#ffffff22" stroke-width="1" stroke-dasharray="3,3" />

      <!-- Axis lines from centre to each structural marker -->
      @for (n of nodes(); track n.dim.name) {
        <line [attr.x1]="cx" [attr.y1]="cy" [attr.x2]="n.mx" [attr.y2]="n.my" stroke="#ffffff18" stroke-width="1" />
      }

      <!-- 100% structural reference frame -->
      <polygon [attr.points]="structuralPolygon()" fill="none" stroke="#ffffff18" stroke-width="1" stroke-dasharray="2,2" />

      <!-- Score polygon — area scales with actual scores -->
      <polygon [attr.points]="scorePolygon()" [attr.fill]="overallColor()" fill-opacity="0.13" [attr.stroke]="overallColor()" stroke-width="1.5" stroke-opacity="0.55" />

      <!-- Structural reference markers (hollow rings at 100% positions) -->
      @for (n of nodes(); track n.dim.name) {
        <circle [attr.cx]="n.mx" [attr.cy]="n.my" [attr.r]="n.isOuter ? 5 : 4"
                fill="none" [attr.stroke]="n.color" stroke-width="1" stroke-opacity="0.30" />
      }

      <!-- Score dots (at score-scaled positions) -->
      @for (n of nodes(); track n.dim.name) {
        <circle [attr.cx]="n.sx" [attr.cy]="n.sy" [attr.r]="n.nodeR"
                [attr.fill]="n.color" stroke="#1a1a2e" stroke-width="2"
                [matTooltip]="nodeTooltip(n)" matTooltipPosition="above" style="cursor:pointer" />
      }

      <!-- Labels at structural positions -->
      @for (n of nodes(); track n.dim.name) {
        <text [attr.x]="n.lx" [attr.y]="n.ly" [attr.text-anchor]="n.anchor" dominant-baseline="middle"
              fill="#ffffffcc" [attr.font-size]="n.isOuter ? 11 : 9" font-weight="600" style="cursor:default"
              [matTooltip]="nodeTooltip(n)" matTooltipPosition="above">{{ n.dim.label }}</text>
        @if (n.score != null && n.isOuter) {
          <text [attr.x]="n.lx" [attr.y]="n.ly + 13" [attr.text-anchor]="n.anchor" dominant-baseline="middle"
                [attr.fill]="n.color" font-size="10">{{ n.score | number:"1.0-0" }}</text>
        }
      }

      <!-- Centre overall score -->
      @if (overallScore() != null) {
        <circle [attr.cx]="cx" [attr.cy]="cy" r="26" [attr.fill]="overallColor()" fill-opacity="0.18" [attr.stroke]="overallColor()" stroke-width="1.5" />
        <text [attr.x]="cx" [attr.y]="cy - 7" text-anchor="middle" dominant-baseline="middle" [attr.fill]="overallColor()" font-size="14" font-weight="700">{{ overallScore()! | number:"1.0-0" }}</text>
        <text [attr.x]="cx" [attr.y]="cy + 10" text-anchor="middle" dominant-baseline="middle" fill="#ffffff77" font-size="9">{{ overallNode()?.label ?? "Score" }}</text>
      }

      <!-- Conviction score badge -->
      @if (convictionScore() != null) {
        <rect x="308" y="355" width="80" height="34" rx="6" fill="#1a1a2e" stroke="#ffffff22" stroke-width="1" />
        <text x="348" y="367" text-anchor="middle" fill="#ffffffaa" font-size="9">ConvictionScore</text>
        <text x="348" y="381" text-anchor="middle" [attr.fill]="overallColor()" font-size="14" font-weight="700">{{ convictionScore()! | number:"1.0-0" }}</text>
      }
    </svg>
  `,
  styles: [`:host { display: block; } .ring-radar-svg { width: 100%; height: auto; max-width: 400px; display: block; margin: 0 auto; }`],
})
export class RingRadarComponent {
  readonly dimensions      = input<ScoreDimension[]>([]);
  readonly convictionScore = input<number | null>(null);

  protected readonly cx         = CX;
  protected readonly cy         = CY;
  protected readonly bgRings    = [OUTER_R * 0.25, OUTER_R * 0.5, OUTER_R * 0.75, OUTER_R];
  protected readonly innerRef   = INNER_R;

  protected readonly overallNode  = computed<ScoreDimension | null>(() =>
    this.dimensions().find(d => d.weight === 0) ?? null);
  protected readonly overallScore = computed<number | null>(() => this.overallNode()?.score ?? null);
  protected readonly overallColor = computed(() => nodeColor(this.overallScore()));

  private readonly sortedNodes = computed<ScoreDimension[]>(() =>
    this.dimensions().filter(d => d.weight > 0).sort((a, b) => a.order - b.order));

  protected readonly nodes = computed<RingNode[]>(() => {
    const dims = this.sortedNodes(); const count = dims.length;
    if (count === 0) return [];
    return dims.map((dim, i) => {
      const deg = (i / count) * 360 - 90;
      const isOuter    = dim.weight > OUTER_WEIGHT_THRESHOLD;
      const structuralR = isOuter ? OUTER_R : INNER_R;
      const lr          = isOuter ? OUTER_LR : INNER_LR;
      const scoreR      = dim.score != null
        ? Math.max(MIN_SCORE_R, (dim.score / 100) * structuralR)
        : MIN_SCORE_R;
      const m = pt(CX, CY, structuralR, deg);
      const s = pt(CX, CY, scoreR, deg);
      const l = pt(CX, CY, lr, deg);
      return {
        dim,
        mx: m.x, my: m.y,
        sx: s.x, sy: s.y,
        lx: l.x, ly: l.y,
        anchor: labelAnchor(deg),
        color: nodeColor(dim.score ?? null),
        score: dim.score ?? null,
        coverage: dim.coverage,
        nodeR: isOuter ? OUTER_NR : INNER_NR,
        isOuter,
      };
    });
  });

  /** Structural reference frame polygon (100% positions). */
  protected readonly structuralPolygon = computed<string>(() =>
    this.nodes().map(n => `${n.mx.toFixed(1)},${n.my.toFixed(1)}`).join(' '));

  /** Score-scaled polygon — area shrinks proportionally to how low scores are. */
  protected readonly scorePolygon = computed<string>(() =>
    this.nodes().map(n => `${n.sx.toFixed(1)},${n.sy.toFixed(1)}`).join(' '));

  protected nodeTooltip(n: RingNode): string {
    const cov = n.coverage.toFixed(0);
    return `${n.dim.label}: ${n.score?.toFixed(1) ?? '--'} / 100 — ${n.dim.description} (${cov}% coverage)`;
  }
}
