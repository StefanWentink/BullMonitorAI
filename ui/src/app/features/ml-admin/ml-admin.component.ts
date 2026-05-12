import { Component, inject, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { DecimalPipe, DatePipe, NgClass } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MlAdminService } from '../../core/services/ml-admin.service';
import { MlModelDescriptor, ModelTrainingResult, ModelTrainingStatus, TrainingSessionResponse } from '../../core/models/ml-admin.model';

@Component({
  selector: 'bm-ml-admin',
  standalone: true,
  imports: [DecimalPipe, DatePipe, NgClass, MatTooltipModule, MatProgressSpinnerModule],
  template: `
    <div class="ml-admin-page">
      <div class="page-header">
        <h1>ML Model Admin</h1>
        <button class="btn-retrain-all" (click)="trainAll()" [disabled]="isTraining()">
          {{ isTraining() ? 'Training…' : 'Retrain All' }}
        </button>
      </div>

      @if (trainSession(); as session) {
        <div class="session-panel" [class.session-running]="session.runStatus === 'Running'">
          <div class="session-header">
            @if (session.runStatus === 'Running') {
              <mat-spinner diameter="18" />
              <span>Training… {{ completedCount(session) }} of {{ session.results.length }} done</span>
            } @else {
              <span>{{ sessionSummary(session) }}</span>
            }
          </div>
          <div class="session-rows">
            @for (r of session.results; track r.modelName) {
              <div class="session-row">
                <span class="s-icon">{{ statusIcon(r.status) }}</span>
                <span class="s-name">{{ r.modelName }}</span>
                <span class="s-dur">{{ duration(r.startedUtc, r.finishedUtc) }}</span>
                <span class="s-stats">
                  @if (r.applicableRows > 0) {
                    {{ r.applicableRows | number }} rows
                    @if (r.positiveRows > 0) { · {{ positiveRatePct(r) }}% pos }
                    @if (r.auc !== null) { · AUC {{ r.auc!.toFixed(3) }} }
                  }
                </span>
                @if (r.reason) {
                  <span class="s-reason" [matTooltip]="r.reason">{{ truncate(r.reason, 55) }}</span>
                }
              </div>
            }
          </div>
        </div>
      }

      @if (loading()) {
        <div class="loading-center">
          <mat-spinner diameter="40" />
        </div>
      }

      @for (model of sortedModels(); track model.name) {
        <div class="model-card" [class.stale]="model.isStale" [class.missing]="!model.modelExists" [class.frozen]="model.state === 'Frozen'" [class.disabled]="model.state === 'Disabled'">

          <!-- Header -->
          <div class="model-header" (click)="toggleCollapse(model.name)">
            <div class="model-name-row">
              <span class="collapse-icon">{{ isCollapsed(model.name) ? '▸' : '▾' }}</span>
              <span class="model-name">{{ model.name }}</span>
              @if (model.state === 'Enabled') {
                <span class="badge enabled-badge" matTooltip="Enabled — active for training and inference">Enabled</span>
              }
              @if (model.state === 'Frozen') {
                <span class="badge frozen-badge" matTooltip="Frozen — used for inference but not retrained">Frozen</span>
              }
              @if (model.state === 'Disabled') {
                <span class="badge disabled-badge" matTooltip="Disabled — skipped for both training and inference">Disabled</span>
              }
              @if (model.isStale) {
                <span class="badge stale-badge" matTooltip="Trained more than 30 days ago">Stale</span>
              }
              @if (!model.modelExists) {
                <span class="badge missing-badge">Not trained</span>
              }
            </div>
            <button class="btn-retrain"
                    (click)="train(model.name); $event.stopPropagation()"
                    [disabled]="trainingModels().has(model.name) || model.state === 'Disabled'"
                    [matTooltip]="model.state === 'Disabled' ? 'Remove from DisabledScenarios to retrain' : model.state === 'Frozen' ? 'Frozen — will override freeze for this model' : ''">
              {{ trainingModels().has(model.name) ? 'Training…' : 'Retrain' }}
            </button>
          </div>

          @if (!isCollapsed(model.name)) {
          <!-- Description -->
          <p class="model-desc">{{ model.description }}</p>

          @if (model.metrics; as m) {
            <!-- Metrics grid -->
            <div class="metrics-grid">
              <div class="metric">
                <span class="metric-label">AUC</span>
                <span class="metric-value" [ngClass]="aucClass(m.auc)">
                  {{ m.auc | number:'1.3-3' }}
                </span>
              </div>
              <div class="metric">
                <span class="metric-label">Accuracy</span>
                <span class="metric-value">{{ m.accuracy | number:'1.3-3' }}</span>
              </div>
              <div class="metric">
                <span class="metric-label">Rows</span>
                <span class="metric-value">{{ m.totalRows | number }}</span>
              </div>
              <div class="metric">
                <span class="metric-label">Positive %</span>
                <span class="metric-value">{{ m.positiveRatePct | number:'1.1-1' }}%</span>
              </div>
              <div class="metric">
                <span class="metric-label">Trained</span>
                <span class="metric-value">{{ m.trainedUtc | date:'dd MMM yyyy HH:mm' }} UTC</span>
              </div>
              <div class="metric">
                <span class="metric-label">Window</span>
                <span class="metric-value">{{ m.trainingFrom }} → {{ m.trainingTo }}</span>
              </div>
            </div>

            <!-- Plain-language quality card -->
            <div class="quality-card" [ngClass]="aucClass(m.auc)">
              <div class="quality-assessment">{{ model.qualityAssessment }}</div>
              <div class="quality-action">{{ model.suggestedAction }}</div>
            </div>

            <!-- AUC bar -->
            <div class="auc-bar-track"
                 matTooltip="AUC {{ m.auc | number:'1.3-3' }} — 0.5 = random, 1.0 = perfect"
                 matTooltipPosition="above">
              <div class="auc-bar-fill {{ aucClass(m.auc) }}"
                   [style.width.%]="m.auc * 100">
              </div>
              <span class="auc-bar-labels">
                <span>0.5 random</span>
                <span>0.65 good</span>
                <span>0.75 strong</span>
              </span>
            </div>

          } @else {
            <div class="no-metrics">No training metrics available. Hit Retrain to generate the first model.</div>
          }
          } <!-- end collapse -->

        </div>
      }
    </div>
  `,
  styles: [`
    .ml-admin-page { padding: 24px; max-width: 960px; margin: 0 auto; color: #e0e0e0; }

    .page-header {
      display: flex; justify-content: space-between; align-items: center; margin-bottom: 24px;
    }
    h1 { font-size: 22px; font-weight: 700; margin: 0; }

    .btn-retrain-all, .btn-retrain {
      background: #69f0ae22; border: 1px solid #69f0ae66; color: #69f0ae;
      border-radius: 6px; padding: 6px 16px; cursor: pointer; font-size: 13px;
      transition: background 0.2s;
    }
    .btn-retrain-all:hover:not(:disabled), .btn-retrain:hover:not(:disabled) { background: #69f0ae44; }
    .btn-retrain-all:disabled, .btn-retrain:disabled { opacity: 0.5; cursor: default; }

    .loading-center { display: flex; justify-content: center; padding: 40px; }

    .model-card {
      background: #1e1e2e; border: 1px solid #ffffff18; border-radius: 10px;
      padding: 18px 20px; margin-bottom: 18px;
    }
    .model-card.stale  { border-color: #ffd74066; }
    .model-card.missing { border-color: #f4433666; }
    .model-card.frozen  { border-color: #42a5f566; opacity: 0.85; }
    .model-card.disabled { border-color: #9e9e9e44; opacity: 0.55; }

    .model-header {
      display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px;
      cursor: pointer; user-select: none;
    }
    .model-header:hover { opacity: 0.9; }
    .model-name-row { display: flex; align-items: center; gap: 8px; }
    .model-name { font-size: 16px; font-weight: 700; font-family: monospace; color: #80deea; }
    .collapse-icon { font-size: 14px; color: #ffffff66; width: 14px; flex-shrink: 0; }

    .badge { font-size: 11px; padding: 2px 8px; border-radius: 10px; font-weight: 600; }
    .stale-badge  { background: #ffd74033; color: #ffd740; }
    .missing-badge { background: #f4433633; color: #f44336; }
    .enabled-badge  { background: #69f0ae33; color: #69f0ae; }
    .frozen-badge  { background: #42a5f533; color: #42a5f5; }
    .disabled-badge { background: #9e9e9e33; color: #9e9e9e; }

    .model-desc { font-size: 12px; color: #ffffffaa; margin: 0 0 14px; line-height: 1.5; }

    .metrics-grid {
      display: grid; grid-template-columns: repeat(3, 1fr); gap: 10px; margin-bottom: 14px;
    }
    .metric { background: #ffffff08; border-radius: 6px; padding: 8px 10px; }
    .metric-label { font-size: 10px; color: #ffffff66; display: block; margin-bottom: 3px; }
    .metric-value { font-size: 13px; font-weight: 600; }

    .quality-card {
      border-radius: 6px; padding: 10px 14px; margin-bottom: 14px;
      border-left: 3px solid currentColor;
    }
    .quality-assessment { font-size: 13px; font-weight: 600; margin-bottom: 5px; }
    .quality-action { font-size: 12px; color: #ffffffcc; line-height: 1.5; }

    .auc-bar-track {
      background: #ffffff18; border-radius: 4px; height: 10px; position: relative;
      margin-bottom: 6px; overflow: visible; cursor: default;
    }
    .auc-bar-fill { height: 100%; border-radius: 4px; transition: width 0.4s ease; }
    .auc-bar-labels {
      display: flex; justify-content: space-between; font-size: 9px;
      color: #ffffff55; margin-top: 2px; padding: 0 2px;
    }

    .no-metrics { font-size: 12px; color: #ffffff55; font-style: italic; padding: 8px 0; }

    /* AUC colour classes */
    .auc-random   { background: #f44336; color: #f44336; }
    .auc-weak     { background: #ff6d00; color: #ff6d00; }
    .auc-moderate { background: #ffd740; color: #ffd740; }
    .auc-good     { background: #80deea; color: #80deea; }
    .auc-strong   { background: #69f0ae; color: #69f0ae; }
    .auc-excellent { background: #b9f6ca; color: #b9f6ca; }

    /* Training session panel */
    .session-panel {
      background: #12122a; border: 1px solid #ffffff22; border-radius: 10px;
      padding: 14px 18px; margin-bottom: 20px;
    }
    .session-panel.session-running { border-color: #80deea55; }
    .session-header { display: flex; align-items: center; gap: 10px; font-size: 13px; font-weight: 600; margin-bottom: 10px; }
    .session-rows { display: flex; flex-direction: column; gap: 3px; }
    .session-row { display: flex; align-items: center; gap: 10px; font-size: 12px; padding: 2px 0; }
    .s-icon { width: 18px; text-align: center; flex-shrink: 0; }
    .s-name { width: 220px; font-family: monospace; color: #80deea; flex-shrink: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .s-dur  { width: 55px; text-align: right; color: #ffffff55; flex-shrink: 0; }
    .s-stats { width: 200px; color: #ffffff44; font-size: 11px; white-space: nowrap; flex-shrink: 0; }
    .s-reason { flex: 1; color: #ffd74099; font-size: 11px; cursor: default; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  `],
})
export class MlAdminComponent implements OnInit, OnDestroy {
  private readonly svc = inject(MlAdminService);
  private pollTimer: ReturnType<typeof setTimeout> | null = null;

  readonly models        = signal<MlModelDescriptor[]>([]);
  readonly loading       = signal(true);
  readonly trainSession  = signal<TrainingSessionResponse | null>(null);
  readonly isTraining    = computed(() => this.trainSession()?.runStatus === 'Running');
  readonly trainingModels = signal<Set<string>>(new Set());
  readonly collapsedModels = signal<Set<string>>(new Set());

  private static readonly stateOrder: Record<string, number> = { 'Enabled': 0, 'Frozen': 1, 'Disabled': 2 };

  readonly sortedModels = computed(() => {
    return [...this.models()].sort((a, b) => {
      const aOrder = MlAdminComponent.stateOrder[a.state] ?? 1;
      const bOrder = MlAdminComponent.stateOrder[b.state] ?? 1;
      if (aOrder !== bOrder) return aOrder - bOrder;
      return a.name.localeCompare(b.name);
    });
  });

  ngOnInit(): void {
    this.loadModels();
    this.checkExistingSession();
  }

  ngOnDestroy(): void {
    if (this.pollTimer) clearTimeout(this.pollTimer);
  }

  loadModels(): void {
    this.loading.set(true);
    this.svc.getModels().subscribe({
      next: models => {
        this.models.set(models);
        // Collapse Disabled models by default on first load
        const disabled = new Set(models.filter(m => m.state === 'Disabled').map(m => m.name));
        this.collapsedModels.update(current => {
          const merged = new Set(current);
          disabled.forEach(n => merged.add(n));
          return merged;
        });
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  toggleCollapse(modelName: string): void {
    this.collapsedModels.update(s => {
      const next = new Set(s);
      if (next.has(modelName)) next.delete(modelName);
      else next.add(modelName);
      return next;
    });
  }

  isCollapsed(modelName: string): boolean {
    return this.collapsedModels().has(modelName);
  }

  trainAll(): void {
    this.svc.trainAll().subscribe({ next: () => this.scheduleNextPoll() });
  }

  train(modelName: string): void {
    this.trainingModels.update(s => new Set([...s, modelName]));
    this.svc.trainModel(modelName).subscribe({
      next: () => setTimeout(() => {
        this.loadModels();
        this.trainingModels.update(s => { const n = new Set(s); n.delete(modelName); return n; });
      }, 60_000),
      error: () => this.trainingModels.update(s => { const n = new Set(s); n.delete(modelName); return n; }),
    });
  }

  aucClass(auc: number): string {
    if (auc < 0.52) return 'auc-random';
    if (auc < 0.57) return 'auc-weak';
    if (auc < 0.62) return 'auc-moderate';
    if (auc < 0.67) return 'auc-good';
    if (auc < 0.73) return 'auc-strong';
    return 'auc-excellent';
  }

  statusIcon(status: ModelTrainingStatus): string {
    switch (status) {
      case 'Queued':   return '⏳';
      case 'Loading':   return '⌛';
      case 'Training': return '🔄';
      case 'Saved':    return '✅';
      case 'Skipped':  return '⏭️';
      case 'Failed':   return '❌';
    }
  }

  duration(started: string | null, finished: string | null): string {
    if (!started) return '';
    const s = new Date(started).getTime();
    const e = finished ? new Date(finished).getTime() : Date.now();
    const secs = Math.round((e - s) / 1000);
    return secs < 60 ? `${secs}s` : `${Math.floor(secs / 60)}m ${secs % 60}s`;
  }

  positiveRatePct(r: ModelTrainingResult): string {
    if (!r.applicableRows || !r.positiveRows) return '';
    return ((r.positiveRows / r.applicableRows) * 100).toFixed(1);
  }

  truncate(s: string, max: number): string {
    return s.length <= max ? s : s.slice(0, max) + '…';
  }

  sessionSummary(session: TrainingSessionResponse): string {
    const saved   = session.results.filter(r => r.status === 'Saved').length;
    const skipped = session.results.filter(r => r.status === 'Skipped').length;
    const failed  = session.results.filter(r => r.status === 'Failed').length;
    return `✅ Completed in ${this.duration(session.startedUtc, session.finishedUtc)} — ${saved} saved, ${skipped} skipped, ${failed} failed`;
  }

  completedCount(session: TrainingSessionResponse): number {
    return session.results.filter(r => !['Queued', 'Training'].includes(r.status)).length;
  }

  private checkExistingSession(): void {
    this.svc.getTrainStatus().subscribe({
      next: session => {
        this.trainSession.set(session);
        if (session.runStatus === 'Running') this.scheduleNextPoll();
      },
    });
  }

  private scheduleNextPoll(): void {
    if (this.pollTimer) clearTimeout(this.pollTimer);
    this.pollTimer = setTimeout(() => this.poll(), 5_000);
  }

  private poll(): void {
    this.svc.getTrainStatus().subscribe({
      next: session => {
        this.trainSession.set(session);
        if (session.runStatus === 'Running') {
          this.scheduleNextPoll();
        } else if (session.runStatus === 'Completed') {
          this.pollTimer = null;
          this.loadModels();
        }
      },
      error: () => this.scheduleNextPoll(),
    });
  }
}
