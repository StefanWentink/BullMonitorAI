import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';

import { RiskAssessment, RiskVerdict } from '../../../core/models/stock-summary.model';

const SEGMENT_COLORS = ['#43a047', '#9ccc65', '#fbc02d', '#fb8c00', '#e53935'];

const FLAG_ICONS: Record<string, string> = {
  Earnings: 'event',
  Swings: 'show_chart',
  Market: 'public',
  Size: 'business',
  Liquidity: 'water_drop',
  Trend: 'trending_down',
};

/**
 * Plain-language risk scale: five segments, a label and the reasons behind it.
 * Colour is never the only signal — the label text and segment count carry the meaning too.
 */
@Component({
  selector: 'bm-risk-meter',
  standalone: true,
  imports: [MatIconModule, MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (risk(); as r) {
      <div class="risk-meter" [class.risk-meter--compact]="compact()">
        <div class="risk-row"
             role="img"
             [attr.aria-label]="'Risk level: ' + r.label + ', ' + r.level + ' of 5. ' + r.headline"
             [matTooltip]="r.headline">
          <span class="risk-segments" aria-hidden="true">
            @for (seg of segments(); track seg.index) {
              <span class="risk-seg"
                    [class.risk-seg--on]="seg.on"
                    [style.background]="seg.on ? seg.color : null"></span>
            }
          </span>
          <span class="risk-label" [style.color]="color()">{{ r.label }} risk</span>
        </div>

        @if (!compact()) {
          <div class="risk-headline">{{ r.headline }}</div>
          @if (r.flags.length > 0) {
            <ul class="risk-flags">
              @for (flag of r.flags; track flag.key) {
                <li class="risk-flag"
                    [class.risk-flag--avoid]="isAvoid(flag.severity)"
                    [matTooltip]="flag.explanation"
                    matTooltipPosition="above">
                  <mat-icon class="risk-flag-icon">{{ icon(flag.key) }}</mat-icon>
                  {{ flag.title }}
                </li>
              }
            </ul>
          }
        }
      </div>
    }
  `,
  styles: [`
    :host { display: block; }
    .risk-row { display: inline-flex; align-items: center; gap: 8px; }
    .risk-segments { display: inline-flex; gap: 3px; }
    .risk-seg { width: 16px; height: 8px; border-radius: 2px; background: #ffffff22; }
    .risk-meter--compact .risk-seg { width: 10px; height: 6px; }
    .risk-label { font-size: 12px; font-weight: 600; white-space: nowrap; }
    .risk-headline { font-size: 12px; opacity: .85; margin: 4px 0; }
    .risk-flags { list-style: none; margin: 4px 0 0; padding: 0; display: flex; flex-wrap: wrap; gap: 4px; }
    .risk-flag { display: inline-flex; align-items: center; gap: 4px; font-size: 11px; padding: 2px 8px;
                 border-radius: 10px; background: #fbc02d26; border: 1px solid #fbc02d66; cursor: default; }
    .risk-flag--avoid { background: #e5393526; border-color: #e5393566; }
    .risk-flag-icon { font-size: 14px; width: 14px; height: 14px; }
  `],
})
export class RiskMeterComponent {
  readonly risk = input<RiskAssessment | null>(null);
  /** Meter + label only (for tables). */
  readonly compact = input(false);

  readonly color = computed(() => SEGMENT_COLORS[Math.min(5, Math.max(1, this.risk()?.level ?? 1)) - 1]);

  readonly segments = computed(() => {
    const level = this.risk()?.level ?? 0;
    const color = this.color();
    return SEGMENT_COLORS.map((_, i) => ({ index: i, on: i < level, color }));
  });

  icon(key: string): string {
    return FLAG_ICONS[key] ?? 'warning';
  }

  isAvoid(severity: RiskVerdict): boolean {
    return severity === 'Avoid';
  }
}
