import { Component, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatButtonModule } from '@angular/material/button';

import { ScoreContributionBreakdown } from '../../../core/models/score-contribution.model';

/**
 * Expandable details showing per-contributor scores and diagnostics.
 *
 * Shows:
 * - Model name, weight, load status
 * - Contributed score (when active)
 * - Category, icon, proxy flags
 * - Roadmap link for faithful implementations
 * - Sub-model breakdown for ensembles
 *
 * Used in collapsible row sections in stock-list or modal dialogs.
 */
@Component({
  selector: 'bm-score-contribution-details',
  standalone: true,
  imports: [
    CommonModule,
    MatExpansionModule,
    MatDividerModule,
    MatChipsModule,
    MatIconModule,
    MatTooltipModule,
    MatButtonModule,
  ],
  template: `
    @if (breakdown()) {
      <div class="contribution-details">
        <!-- Header note -->
        @if (breakdown()!.ideasNote) {
          <div class="ideas-note">
            <mat-icon>info</mat-icon>
            <span>{{ breakdown()!.ideasNote }}</span>
          </div>
        }

        <!-- Contributor list -->
        <mat-accordion class="contributor-list">
          @for (contributor of breakdown()!.contributors; track contributor.name) {
            <mat-expansion-panel>
              <mat-expansion-panel-header>
                <mat-panel-title>
                  <span class="contributor-icon">{{ contributor.iconEmoji || '📊' }}</span>
                  <span class="contributor-name">{{ contributor.name }}</span>
                </mat-panel-title>
                <mat-panel-description>
                  <span class="weight-label">Weight: {{ (contributor.weight * 100).toFixed(1) }}%</span>
                  @if (contributor.isLoaded) {
                    <mat-chip-set aria-label="Status">
                      <mat-chip [highlighted]="true" size="small">
                        <mat-icon>check_circle</mat-icon>
                        Loaded
                      </mat-chip>
                    </mat-chip-set>
                  } @else {
                    <mat-chip-set aria-label="Status">
                      <mat-chip size="small">
                        <mat-icon>error_outline</mat-icon>
                        Not Loaded
                      </mat-chip>
                    </mat-chip-set>
                  }
                  @if (contributor.isProxyImplementation) {
                    <mat-chip-set aria-label="Implementation">
                      <mat-chip size="small">
                        <mat-icon>construction</mat-icon>
                        Proxy
                      </mat-chip>
                    </mat-chip-set>
                  }
                </mat-panel-description>
              </mat-expansion-panel-header>

              <div class="panel-content">
                <!-- Category & status -->
                @if (contributor.category) {
                  <div class="detail-row">
                    <label>Category:</label>
                    <span>{{ contributor.category }}</span>
                  </div>
                }

                <!-- Applicability -->
                <div class="detail-row">
                  <label>Applicable:</label>
                  <span>{{ contributor.isApplicable ? 'Yes' : 'No' }}</span>
                </div>

                <!-- Contributed score -->
                @if (contributor.contributedScore !== null && contributor.contributedScore !== undefined) {
                  <div class="detail-row">
                    <label>Contributed Score:</label>
                    <span class="score-value">{{ contributor.contributedScore.toFixed(1) }}</span>
                  </div>
                } @else {
                  <div class="detail-row">
                    <label>Contributed Score:</label>
                    <span class="muted">Not available</span>
                  </div>
                }

                <!-- Reason for unavailability -->
                @if (contributor.reason) {
                  <div class="detail-row">
                    <label>Reason:</label>
                    <span class="reason-text">{{ contributor.reason }}</span>
                  </div>
                }

                <!-- Sub-models for ensembles -->
                @if (contributor.subModels && contributor.subModels.length > 0) {
                  <div class="submodels-section">
                    <label>Sub-models:</label>
                    <div class="submodel-list">
                      @for (subModel of contributor.subModels; track subModel.name) {
                        <div class="submodel-item">
                          <span>{{ subModel.name }}</span>
                          <span class="submodel-weight">({{ (subModel.weight * 100).toFixed(1) }}%)</span>
                          <span class="submodel-score">{{ subModel.score.toFixed(1) }}</span>
                        </div>
                      }
                    </div>
                  </div>
                }

                <!-- Proxy implementation note -->
                @if (contributor.isProxyImplementation && contributor.faithfulImplementationBacklogItem) {
                  <mat-divider></mat-divider>
                  <div class="proxy-note">
                    <mat-icon>lightbulb_outline</mat-icon>
                    <span>
                      Proxy implementation. Faithful version tracked in
                      <strong>{{ contributor.faithfulImplementationBacklogItem }}</strong>
                    </span>
                  </div>
                }
              </div>
            </mat-expansion-panel>
          }
        </mat-accordion>
      </div>
    }
  `,
  styles: [`
    .contribution-details {
      padding: 12px 0;
      background: transparent;
    }

    .ideas-note {
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 12px;
      margin-bottom: 12px;
      border-left: 4px solid var(--mdc-theme-primary, #3f51b5);
      background-color: rgba(63, 81, 181, 0.05);
      border-radius: 2px;

      mat-icon {
        font-size: 18px;
        color: var(--mdc-theme-primary, #3f51b5);
      }

      span {
        font-size: 12px;
        color: rgba(0, 0, 0, 0.87);
      }
    }

    .contributor-list {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }

    .contributor-icon {
      font-size: 20px;
      margin-right: 8px;
    }

    .contributor-name {
      font-weight: 500;
      color: rgba(0, 0, 0, 0.87);
    }

    .weight-label {
      font-size: 12px;
      color: rgba(0, 0, 0, 0.6);
      margin-right: 12px;
    }

    mat-chip-set {
      display: inline-flex;
      gap: 4px;
      margin-right: 8px;

      mat-chip {
        font-size: 11px;
        height: 24px;
        padding: 0 8px;

        mat-icon {
          font-size: 14px;
          margin-right: 4px;
        }
      }
    }

    .panel-content {
      padding: 12px 16px;
      display: flex;
      flex-direction: column;
      gap: 12px;
    }

    .detail-row {
      display: grid;
      grid-template-columns: 120px 1fr;
      gap: 8px;
      font-size: 12px;

      label {
        font-weight: 500;
        color: rgba(0, 0, 0, 0.6);
      }

      span {
        color: rgba(0, 0, 0, 0.87);

        &.muted {
          color: rgba(0, 0, 0, 0.4);
          font-style: italic;
        }

        &.score-value {
          font-weight: 600;
          color: var(--mdc-theme-primary, #3f51b5);
        }

        &.reason-text {
          background: rgba(255, 152, 0, 0.1);
          padding: 2px 6px;
          border-radius: 2px;
          color: #e65100;
        }
      }
    }

    .submodels-section {
      label {
        display: block;
        font-weight: 500;
        color: rgba(0, 0, 0, 0.6);
        margin-bottom: 8px;
        font-size: 12px;
      }
    }

    .submodel-list {
      display: flex;
      flex-direction: column;
      gap: 6px;
      margin-left: 12px;
      padding-left: 12px;
      border-left: 2px solid rgba(0, 0, 0, 0.12);
    }

    .submodel-item {
      display: grid;
      grid-template-columns: 1fr auto auto;
      gap: 8px;
      font-size: 11px;
      color: rgba(0, 0, 0, 0.6);

      .submodel-weight {
        color: rgba(0, 0, 0, 0.4);
      }

      .submodel-score {
        font-weight: 600;
        color: var(--mdc-theme-primary, #3f51b5);
        min-width: 40px;
        text-align: right;
      }
    }

    .proxy-note {
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 8px;
      background-color: rgba(255, 152, 0, 0.05);
      border-radius: 2px;
      font-size: 12px;

      mat-icon {
        font-size: 16px;
        color: #ff9800;
      }

      span {
        color: #e65100;

        strong {
          font-weight: 600;
        }
      }
    }
  `],
})
export class ScoreContributionDetailsComponent {
  readonly breakdown = input<ScoreContributionBreakdown | null>(null);
  readonly closed = output<void>();
}
