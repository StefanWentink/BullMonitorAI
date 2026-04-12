import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreDimension } from '../../../core/models/stock-detail.model';

// ── Layout constants ──────────────────────────────────────────────────────────
const CX      = 250;
const CY      = 250;
const MAX_R   = 160;   // radius for score = 100
const LABEL_R = 210;   // radius for axis label text
const RINGS   = [25, 50, 75, 100];

interface RadarAxis {
  dim:    ScoreDimension;
  score:  number;
  /** Vertex at this dimension's score value */
  px: number; py: number;
  /** Outer axis endpoint (at MAX_R) */
  ex: number; ey: number;
  /** Label anchor point */
  lx: number; ly: number;
  angle:  number;
  anchor: 'start' | 'middle' | 'end';
  color:  string;
}

interface RingLabel {
  x: number; y: number; value: number;
}

function radarColor(v: number): string {
  if (v >= 75) return '#69f0ae';
  if (v >= 60) return '#80deea';
  if (v >= 45) return '#ffd740';
  if (v >= 30) return '#ff6d00';
  return '#f44336';
}

@Component({
  selector: 'bm-score-radar',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule],
  template: `
    @if (axes().length >= 3) {
      <svg viewBox="0 0 500 500" xmlns="http://www.w3.org/2000/svg" class="radar-svg">

        <!-- Background rings -->
        @for (r of ringRadii(); track r.r) {
          <circle [attr.cx]="cx" [attr.cy]="cy" [attr.r]="r.r"
                  fill="none" stroke="#ffffff22" stroke-width="1" />
          <text [attr.x]="ringLabel().x" [attr.y]="ringLabel().y - r.r + 8"
                text-anchor="middle" fill="#ffffff55" font-size="10">{{ r.v }}</text>
        }

        <!-- Axis spokes -->
        @for (ax of axes(); track ax.dim.name) {
          <line [attr.x1]="cx" [attr.y1]="cy"
                [attr.x2]="ax.ex" [attr.y2]="ax.ey"
                stroke="#ffffff33" stroke-width="1" />
        }

        <!-- Filled score polygon -->
        <polygon [attr.points]="scorePoly()"
                 [attr.fill]="overallColor() + '2e'"
                 [attr.stroke]="overallColor()"
                 stroke-width="1.5"
                 stroke-linejoin="round" />

        <!-- Score vertices -->
        @for (ax of axes(); track ax.dim.name) {
          <circle [attr.cx]="ax.px" [attr.cy]="ax.py" r="5.5"
                  [attr.fill]="ax.color" stroke="#1e1e1e" stroke-width="1.5"
                  [matTooltip]="ax.dim.label + ': ' + ax.score + ' / 100 — ' + ax.dim.description"
                  matTooltipPosition="above"
                  style="cursor:pointer" />
        }

        <!-- Axis labels -->
        @for (ax of axes(); track ax.dim.name) {
          <text [attr.x]="ax.lx" [attr.y]="ax.ly - 7"
                [attr.text-anchor]="ax.anchor"
                [attr.fill]="ax.color"
                font-size="12" font-weight="600"
                [matTooltip]="ax.dim.description"
                matTooltipPosition="above"
                style="cursor:default">{{ ax.dim.label }}</text>
          <text [attr.x]="ax.lx" [attr.y]="ax.ly + 7"
                [attr.text-anchor]="ax.anchor"
                fill="#ffffffaa" font-size="11">{{ ax.score | number:'1.0-1' }}</text>
        }

      </svg>
    }
  `,
  styles: [`
    :host { display: block; }
    .radar-svg {
      width: 100%;
      height: auto;
      max-width: 460px;
      display: block;
      margin: 0 auto;
    }
  `],
})
export class ScoreRadarComponent {
  readonly dimensions = input<ScoreDimension[]>([]);

  protected readonly cx = CX;
  protected readonly cy = CY;

  protected readonly axes = computed<RadarAxis[]>(() => {
    const dims = this.dimensions()
      .filter(d => d.name !== 'Overall' && d.score != null)
      .sort((a, b) => a.order - b.order);
    const n = dims.length;
    if (n < 3) return [];

    return dims.map((dim, i) => {
      const angle  = (2 * Math.PI * i / n) - Math.PI / 2;
      const c      = Math.cos(angle);
      const s      = Math.sin(angle);
      const scoreR = (dim.score! / 100) * MAX_R;
      const anchor: 'start' | 'middle' | 'end' =
        c >  0.25 ? 'start' :
        c < -0.25 ? 'end'   : 'middle';
      return {
        dim,
        score:  dim.score!,
        px:     CX + scoreR * c,
        py:     CY + scoreR * s,
        ex:     CX + MAX_R   * c,
        ey:     CY + MAX_R   * s,
        lx:     CX + LABEL_R * c,
        ly:     CY + LABEL_R * s,
        angle,
        anchor,
        color:  radarColor(dim.score!),
      };
    });
  });

  protected readonly scorePoly = computed(() =>
    this.axes().map(ax => `${ax.px},${ax.py}`).join(' ')
  );

  protected readonly overallColor = computed(() => {
    const dims = this.dimensions().filter(d => d.name !== 'Overall' && d.score != null);
    if (dims.length === 0) return '#ffd740';
    const avg = dims.reduce((s, d) => s + d.score!, 0) / dims.length;
    return radarColor(avg);
  });

  protected readonly ringRadii = computed(() =>
    RINGS.map(v => ({ r: (v / 100) * MAX_R, v }))
  );

  /** Position the ring labels in the angular gap between axis 0 and axis 1 */
  protected readonly ringLabel = computed(() => {
    const n = this.axes().length;
    if (n < 3) return { x: CX, y: CY };
    const la = -Math.PI / 2 + Math.PI / n;
    return { x: CX + (MAX_R + 4) * Math.cos(la), y: CY + (MAX_R + 4) * Math.sin(la) };
  });
}
