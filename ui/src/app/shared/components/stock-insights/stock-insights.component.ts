import { Component, computed, input } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatIconModule } from '@angular/material/icon';
import { StockDetail } from '../../../core/models/stock-detail.model';

interface Insight {
  type: 'strength' | 'warning' | 'info';
  text: string;
  detail?: string;
}

@Component({
  selector: 'bm-stock-insights',
  standalone: true,
  imports: [MatTooltipModule, MatIconModule],
  template: `
    @if (insights().length > 0) {
      <div class="insights-grid">
        @for (item of insights(); track item.text) {
          <div class="insight-item insight-{{ item.type }}"
               [matTooltip]="item.detail ?? ''"
               [matTooltipDisabled]="!item.detail"
               matTooltipPosition="right">
            <mat-icon class="insight-icon">{{ iconFor(item.type) }}</mat-icon>
            <span class="insight-text">{{ item.text }}</span>
          </div>
        }
      </div>
    }
  `,
  styles: [`
    :host { display: block; }

    .insights-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(340px, 1fr));
      gap: 8px;
    }

    .insight-item {
      display: flex;
      align-items: flex-start;
      gap: 8px;
      padding: 9px 12px;
      border-radius: 6px;
      border-left: 3px solid currentColor;
      font-size: 0.83rem;
      line-height: 1.4;
      cursor: default;
    }

    .insight-strength {
      color: #69f0ae;
      background: rgba(105, 240, 174, 0.07);
      border-color: #69f0ae;
      .insight-icon { color: #69f0ae; }
    }

    .insight-warning {
      color: #ffd740;
      background: rgba(255, 215, 64, 0.07);
      border-color: #ffd740;
      .insight-icon { color: #ffd740; }
    }

    .insight-info {
      color: #80deea;
      background: rgba(128, 222, 234, 0.07);
      border-color: #80deea;
      .insight-icon { color: #80deea; }
    }

    .insight-icon {
      font-size: 16px;
      width: 16px;
      height: 16px;
      flex-shrink: 0;
      margin-top: 1px;
    }

    .insight-text { color: #e0e0e0; }
  `],
})
export class StockInsightsComponent {
  readonly stock = input.required<StockDetail>();

  protected iconFor(type: 'strength' | 'warning' | 'info'): string {
    return type === 'strength' ? 'check_circle' : type === 'warning' ? 'warning' : 'info';
  }

  readonly insights = computed<Insight[]>(() => {
    const s  = this.stock();
    const z  = s.latestZacks;
    const t  = s.latestTipRanks;
    const items: Insight[] = [];

    const overall   = s.scores.find(d => d.name === 'Overall')?.score;
    const momentum  = s.scores.find(d => d.name === 'Momentum')?.score;
    const sentiment = s.scores.find(d => d.name === 'Sentiment')?.score;

    // ── Overall score ───────────────────────────────────────────────────────────
    if (overall != null && overall >= 75)
      items.push({ type: 'strength', text: `Strong composite score of ${overall.toFixed(1)}/100 — most major signals are aligned bullishly.` });
    else if (overall != null && overall < 35)
      items.push({ type: 'warning', text: `Very low composite score of ${overall.toFixed(1)}/100 — most signals point negative.` });

    // ── Zacks Rank ──────────────────────────────────────────────────────────────
    if (s.zacksRank === 1)
      items.push({ type: 'strength', text: 'Zacks Rank #1 Strong Buy: earnings estimates are being revised strongly upward.', detail: 'Zacks Rank 1 stocks have historically outperformed the S&P 500 since 1988.' });
    else if (s.zacksRank === 2)
      items.push({ type: 'strength', text: 'Zacks Rank #2 Buy: positive earnings revision trend.' });
    else if (s.zacksRank === 4)
      items.push({ type: 'warning', text: 'Zacks Rank #4 Sell: analysts are actively cutting earnings estimates.' });
    else if (s.zacksRank === 5)
      items.push({ type: 'warning', text: 'Zacks Rank #5 Strong Sell: significant downward earnings revision pressure.' });

    // ── SmartScore ──────────────────────────────────────────────────────────────
    if (s.smartScore != null && s.smartScore >= 8)
      items.push({ type: 'strength', text: `TipRanks SmartScore of ${s.smartScore}/10 — scores 8+ have historically outperformed the S&P 500.` });
    else if (s.smartScore != null && s.smartScore <= 3)
      items.push({ type: 'warning', text: `Low SmartScore of ${s.smartScore}/10 — below typical buy thresholds.` });

    // ── RS Rating ───────────────────────────────────────────────────────────────
    const rs = s.meta?.rsRating;
    if (rs != null && rs >= 80)
      items.push({ type: 'strength', text: `RS Rating ${rs.toFixed(0)}: top-quintile 12-month price performer vs all tracked stocks.`, detail: 'IBD research shows market leaders typically have RS Ratings above 80 before their biggest price moves.' });
    else if (rs != null && rs < 30)
      items.push({ type: 'warning', text: `Weak RS Rating of ${rs.toFixed(0)}: underperforming 70%+ of tracked stocks over the last 12 months.` });

    // ── Analyst coverage & upside ───────────────────────────────────────────────
    const upside = s.analystUpsidePercent ?? 0;
    if (s.analystCount >= 5 && upside >= 0.15)
      items.push({ type: 'strength', text: `${s.analystCount} analysts see ${(upside * 100).toFixed(0)}% upside from the current price.` });
    else if (s.analystCount > 0 && s.analystCount < 5)
      items.push({ type: 'info', text: `Low analyst coverage (${s.analystCount} analyst${s.analystCount !== 1 ? 's' : ''}) — consensus is less statistically reliable.` });

    // ── Expected price ──────────────────────────────────────────────────────────
    const eu = s.meta?.expectedUpsidePercentage ?? 0;
    if (eu >= 0.12)
      items.push({ type: 'strength', text: `Coverage-adjusted expected price implies ${(eu * 100).toFixed(0)}% upside.` });
    else if (eu <= -0.08)
      items.push({ type: 'warning', text: `Expected price is ${(Math.abs(eu) * 100).toFixed(0)}% below current price — consensus targets suggest downside risk.` });

    // ── Valuation ───────────────────────────────────────────────────────────────
    if (t?.pe != null && t.pe > 0 && t.pe < 15)
      items.push({ type: 'strength', text: `Low trailing P/E of ${t.pe.toFixed(1)}× — potentially undervalued versus the broader market.` });
    else if (t?.pe != null && t.pe > 50)
      items.push({ type: 'warning', text: `Elevated trailing P/E of ${t.pe.toFixed(1)}× — priced for high growth; sensitive to estimate misses.` });

    if (t?.pegRatio != null && t.pegRatio > 0 && t.pegRatio < 1)
      items.push({ type: 'strength', text: `PEG ratio of ${t.pegRatio.toFixed(2)} — below 1.0 (growth at a reasonable price territory).`, detail: 'A PEG below 1 means you pay less than 1× for each unit of projected growth — Peter Lynch\'s classic value signal.' });
    else if (t?.pegRatio != null && t.pegRatio > 3)
      items.push({ type: 'warning', text: `High PEG of ${t.pegRatio.toFixed(1)} — growth expectations may not justify the current valuation.` });

    // ── EPS growth & surprise ────────────────────────────────────────────────────
    if (z?.epsCurrentYearEstimate != null && z.epsNextYearEstimate != null && z.epsCurrentYearEstimate > 0) {
      const g = (z.epsNextYearEstimate - z.epsCurrentYearEstimate) / Math.abs(z.epsCurrentYearEstimate);
      if (g >= 0.10)
        items.push({ type: 'strength', text: `EPS expected to grow ${(g * 100).toFixed(0)}% next year ($${z.epsCurrentYearEstimate.toFixed(2)} → $${z.epsNextYearEstimate.toFixed(2)}).` });
      else if (g <= -0.10)
        items.push({ type: 'warning', text: `EPS expected to fall ${(Math.abs(g) * 100).toFixed(0)}% next year — negative earnings growth momentum.` });
    }
    if (z?.epsLatestSurprise != null && z.epsLatestSurprise > 0)
      items.push({ type: 'strength', text: `Latest earnings beat estimates by $${z.epsLatestSurprise.toFixed(2)} per share.` });
    else if (z?.epsLatestSurprise != null && z.epsLatestSurprise < 0)
      items.push({ type: 'warning', text: `Latest earnings missed estimates by $${Math.abs(z.epsLatestSurprise).toFixed(2)} per share.` });

    // ── Dividend ─────────────────────────────────────────────────────────────────
    if (s.dividendYield != null) {
      const yPct = Number(s.dividendYield) * 100;
      if (yPct >= 2 && yPct <= 6)
        items.push({ type: 'strength', text: `Healthy dividend yield of ${yPct.toFixed(1)}% — within the 2–6% sweet spot for sustainable income.` });
      else if (yPct > 8)
        items.push({ type: 'warning', text: `Very high dividend yield of ${yPct.toFixed(1)}% — may indicate financial stress or an unsustainable payout.` });
    }

    // ── Insider activity ─────────────────────────────────────────────────────────
    if (t?.insiderBuyersCount3M != null && t.insiderBuyersCount3M >= 3)
      items.push({ type: 'strength', text: `${t.insiderBuyersCount3M} distinct insiders bought shares in the last 90 days — cluster buy signal.`, detail: 'Multiple independent insiders buying simultaneously is a strong conviction indicator that insiders see undervaluation.' });
    else if (t?.insiderSellCount3M != null && t.insiderBuyCount3M != null
             && t.insiderSellCount3M > (t.insiderBuyCount3M ?? 0) * 2 && t.insiderSellCount3M > 3)
      items.push({ type: 'warning', text: `Insiders sold ${t.insiderSellCount3M} vs ${t.insiderBuyCount3M ?? 0} buy transactions in the last 90 days — net insider selling.` });

    // ── Short interest ────────────────────────────────────────────────────────────
    const si = s.meta?.shortInterestPercent;
    if (si != null) {
      const siPct = Number(si) * 100;
      if (siPct >= 30)
        items.push({ type: 'warning', text: `Very high short interest of ${siPct.toFixed(1)}% — conviction score hard-capped at 40. Elevated bearish positioning or potential squeeze.` });
      else if (siPct >= 20)
        items.push({ type: 'warning', text: `High short interest of ${siPct.toFixed(1)}% — significant bearish sentiment. Conviction score penalised.` });
    }

    // ── Earnings proximity ─────────────────────────────────────────────────────
    const days = s.meta?.daysUntilEarnings;
    if (days != null && days <= 5)
      items.push({ type: 'warning', text: days === 0 ? 'Earnings announced today — elevated volatility expected.' : `Earnings in ${days} day${days !== 1 ? 's' : ''} — near-term uncertainty elevated and an earnings risk penalty is applied.` });

    // ── Momentum & Sentiment ───────────────────────────────────────────────────
    if (momentum != null && momentum >= 70)
      items.push({ type: 'strength', text: `Strong momentum score (${momentum.toFixed(0)}/100) — price trending above key moving averages with positive investor flows.` });
    else if (momentum != null && momentum < 30)
      items.push({ type: 'warning', text: `Weak momentum (${momentum.toFixed(0)}/100) — price underperforming on most timeframes.` });

    if (sentiment != null && sentiment >= 70)
      items.push({ type: 'strength', text: `High sentiment score (${sentiment.toFixed(0)}/100) — positive news flow, blogger consensus and investor interest aligned.` });

    // ── Sort: warnings first, then strengths, then info ───────────────────────
    return [
      ...items.filter(i => i.type === 'warning'),
      ...items.filter(i => i.type === 'strength'),
      ...items.filter(i => i.type === 'info'),
    ];
  });
}
