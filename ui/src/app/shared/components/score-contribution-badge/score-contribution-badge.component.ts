import { Component, input, output, computed } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';

import { ScoreContributionBreakdown } from '../../../core/models/score-contribution.model';

/**
 * Badge showing score contributor status (model-readiness, participation).
 *
 * Displays emoji icons from contributors with a badge count.
 * When clicked, emits event to show detailed contributor breakdown.
 *
 * Examples:
 * - "🛡️ 2" = 2 contributors loaded and applicable
 * - "🛡️💡 1" = Defensive overlay + Consensus momentum, 1 loaded
 * - "⚠️ All disabled" = No contributors active
 */
@Component({
  selector: 'bm-score-contribution-badge',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <button
      mat-icon-button
      (click)="onClick()"
      [matTooltip]="tooltip()"
      matTooltipPosition="above"
      class="contributor-badge-btn"
      [disabled]="!breakdown()"
    >
      <span class="emoji-stack">{{ activeEmojis() }}</span>
      @if (activeCount() > 0) {
        <span class="badge-count">{{ activeCount() }}</span>
      }
    </button>
  `,
  styles: [`
    .contributor-badge-btn {
      position: relative;
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 4px 8px;
      min-width: 0;
      font-size: 14px;
      height: auto;

      &:disabled {
        opacity: 0.4;
        cursor: default;
      }
    }

    .emoji-stack {
      display: inline-block;
      line-height: 1;
      letter-spacing: -2px;
    }

    .badge-count {
      font-size: 11px;
      font-weight: 600;
      background: var(--mdc-theme-secondary, #ff4081);
      color: white;
      padding: 1px 4px;
      border-radius: 10px;
      min-width: 18px;
      text-align: center;
      line-height: 1.2;
    }
  `],
})
export class ScoreContributionBadgeComponent {
  readonly breakdown = input<ScoreContributionBreakdown | null>(null);
  readonly detailsClicked = output<ScoreContributionBreakdown>();

  /**
   * Count of loaded and applicable contributors.
   */
  readonly activeCount = computed(() => {
    const bd = this.breakdown();
    if (!bd?.contributors?.length) return 0;
    return bd.contributors.filter(c => c.isLoaded && c.isApplicable).length;
  });

  /**
   * Concatenated emoji icons from active contributors.
   */
  readonly activeEmojis = computed(() => {
    const bd = this.breakdown();
    if (!bd?.contributors?.length) return '⚠️';

    const emojis = bd.contributors
      .filter(c => c.isLoaded && c.isApplicable && c.iconEmoji)
      .map(c => c.iconEmoji!)
      .join('');

    return emojis || '⚠️';
  });

  /**
   * Build tooltip text showing contributor status.
   */
  readonly tooltip = computed(() => {
    const bd = this.breakdown();
    if (!bd?.contributors?.length) return 'No contributors registered';

    const active = bd.contributors.filter(c => c.isLoaded && c.isApplicable);
    const total = bd.contributors.length;

    if (active.length === 0) {
      return `No active contributors (${total} configured but not loaded)`;
    }

    const names = active.map(c => c.name).join(', ');
    return `${active.length}/${total} contributors active: ${names}. Click to expand.`;
  });

  onClick(): void {
    if (this.breakdown()) {
      this.detailsClicked.emit(this.breakdown()!);
    }
  }
}
