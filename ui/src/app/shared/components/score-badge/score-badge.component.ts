import { Component, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { scoreClass } from '../../score-meta';

@Component({
  selector: 'bm-score-badge',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule],
  template: `
    <span
      class="score-badge {{ scoreClass(value()) }}"
      [matTooltip]="tooltip()"
      matTooltipPosition="above"
    >
      {{ value() != null ? (value()! | number: '1.0-1') : '–' }}
    </span>
  `,
  styles: [`
    .score-badge {
      display: inline-block;
      min-width: 42px;
      padding: 2px 8px;
      border-radius: 12px;
      font-size: 0.78rem;
      font-weight: 600;
      text-align: center;
      letter-spacing: 0.02em;
    }
    .score-strong-buy  { background: #1b5e20; color: #a5d6a7; }
    .score-buy         { background: #2e7d32; color: #c8e6c9; }
    .score-hold        { background: #f57f17; color: #fff9c4; }
    .score-sell        { background: #bf360c; color: #ffccbc; }
    .score-strong-sell { background: #b71c1c; color: #ffcdd2; }
    .score-null        { background: #37474f; color: #90a4ae; }
  `],
})
export class ScoreBadgeComponent {
  readonly value = input<number | null>(null);
  readonly tooltip = input('');
  readonly scoreClass = scoreClass;
}
