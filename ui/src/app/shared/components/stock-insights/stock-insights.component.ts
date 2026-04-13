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
    const s   = this.stock();
    const z   = s.latestZacks;
    const t   = s.latestTipRanks;
    const ip  = s.investmentProfile;
    const items: Insight[] = [];

    const dim = (name: string) => s.scores.find(d => d.name === name)?.score ?? null;
    const overall   = dim('Overall');
    const momentum  = dim('Momentum');
    const trend     = s.scores.find(d => d.name === 'Momentum')?.subScores?.find(d => d.name === 'TrendAlignment')?.score ?? null;
    const rs        = s.meta?.rsRating;
    const epsBeat   = s.meta?.epsBeatStreak;
    const si        = s.meta?.shortInterestPercent;
    const days      = s.meta?.daysUntilEarnings;
    const upside    = s.analystUpsidePercent ?? 0;

    // ── Diamond & profile qualifications ──────────────────────────────────────────
    if (ip?.isDiamond)
      items.push({ type: 'strength', text: '💎 Diamond: confirmed quick-win momentum backed by long-term or medium-term quality conviction — the highest-conviction buy signal.', detail: 'A Diamond stock qualifies as a QuickWin AND satisfies at least one of the long-term or medium-term buy profiles simultaneously. Rare and highly selective.' });

    const profileCount = [ip?.isLongTermBuy, ip?.isMediumTermBuy, ip?.isQuickWin].filter(Boolean).length;
    if (profileCount >= 2 && !ip?.isDiamond)
      items.push({ type: 'strength', text: `Qualifies for ${profileCount} investment profiles simultaneously — multi-horizon conviction across different time frames.` });
    else if (ip?.isLongTermBuy)
      items.push({ type: 'strength', text: 'Long-term Compounder: strong fundamentals, earnings execution and analyst conviction meet the buy-and-hold quality bar.' });
    else if (ip?.isMediumTermBuy)
      items.push({ type: 'strength', text: 'Catalyst play: a catalyst is building — analysts raising targets, smart money entering, meaningful upside potential.' });
    else if (ip?.isQuickWin)
      items.push({ type: 'strength', text: 'Quick Win: confirmed price momentum, strong RS Rating and crowd alignment — expect market outperformance in the next 3 months.' });

    // ── EPS beat streak ───────────────────────────────────────────────────────────
    if (epsBeat != null && epsBeat >= 6)
      items.push({ type: 'strength', text: `Beat analyst EPS estimates for ${epsBeat} consecutive quarters — exceptional earnings execution consistency.`, detail: 'A 6+ quarter EPS beat streak is a rare signal of management credibility and earnings visibility.' });
    else if (epsBeat != null && epsBeat >= 3)
      items.push({ type: 'strength', text: `${epsBeat} consecutive EPS beats — reliable earnings execution trend building.` });
    else if (epsBeat === 0)
      items.push({ type: 'warning', text: 'Most recent earnings missed analyst estimates — the execution record is interrupted.' });

    // ── RS Rating & breakout ──────────────────────────────────────────────────────
    if (rs != null && rs >= 90)
      items.push({ type: 'strength', text: `RS Rating ${rs.toFixed(0)}: outperforming ${rs.toFixed(0)}% of all tracked stocks over 12 months — elite price leadership.`, detail: 'IBD research: the biggest winning stocks typically show RS Ratings above 80 before their major price advances.' });
    else if (rs != null && rs >= 80)
      items.push({ type: 'strength', text: `RS Rating ${rs.toFixed(0)}: top-quintile price performer — institutional-grade momentum.` });
    else if (rs != null && rs < 30)
      items.push({ type: 'warning', text: `RS Rating ${rs.toFixed(0)}: underperforming ${(100 - rs).toFixed(0)}% of tracked stocks over the past year — price trend structurally weak.` });

    // ── 52W high proximity and trend alignment ───────────────────────────────────
    if (trend != null && trend >= 85) {
      items.push({ type: 'strength', text: 'Full trend alignment: price above SMA-21, SMA-50 and SMA-200 with golden-cross configuration — near or above 52W high territory.',
        detail: 'SMA-21 > SMA-50 > SMA-200 with price above all three is the textbook institutional accumulation formation.'
      });
    } else if (trend != null && trend < 25) {
      items.push({ type: 'warning', text: 'Price is below multiple key moving averages — trend is structurally broken. Wait for SMA recapture before committing.' });
    }

    // ── Zacks Rank ──────────────────────────────────────────────────────────────
    if (s.zacksRank === 1)
      items.push({ type: 'strength', text: 'Zacks Rank #1 Strong Buy — analysts are actively and broadly raising earnings estimates.', detail: 'Zacks Rank 1 stocks have historically outperformed the S&P 500 by a wide margin since 1988.' });
    else if (s.zacksRank === 2)
      items.push({ type: 'strength', text: 'Zacks Rank #2 Buy — positive earnings revision momentum building.' });
    else if (s.zacksRank === 4)
      items.push({ type: 'warning', text: 'Zacks Rank #4 Sell — analysts are actively cutting earnings estimates. Momentum is eroding.' });
    else if (s.zacksRank === 5)
      items.push({ type: 'warning', text: 'Zacks Rank #5 Strong Sell — significant downward earnings revision pressure. Avoid until trend reverses.' });

    // ── SmartScore ──────────────────────────────────────────────────────────────
    if (s.smartScore != null && s.smartScore >= 9)
      items.push({ type: 'strength', text: `TipRanks SmartScore ${s.smartScore}/10 — near-perfect composite of analyst, insider, news and investor signals.` });
    else if (s.smartScore != null && s.smartScore >= 8)
      items.push({ type: 'strength', text: `SmartScore ${s.smartScore}/10 — above the 8+ historical outperformance threshold.` });
    else if (s.smartScore != null && s.smartScore <= 3)
      items.push({ type: 'warning', text: `Low SmartScore ${s.smartScore}/10 — multiple TipRanks signals are negative simultaneously.` });

    // ── Analyst coverage & upside ────────────────────────────────────────────────
    if (s.analystCount >= 10 && upside >= 0.20)
      items.push({ type: 'strength', text: `${s.analystCount} analysts — strong coverage consensus — see ${(upside * 100).toFixed(0)}% upside to consensus target.` });
    else if (s.analystCount >= 5 && upside >= 0.15)
      items.push({ type: 'strength', text: `${s.analystCount} analysts see ${(upside * 100).toFixed(0)}% upside to consensus target.` });
    else if (s.analystCount > 0 && s.analystCount < 4)
      items.push({ type: 'info', text: `Only ${s.analystCount} analyst${s.analystCount !== 1 ? 's' : ''} covering this stock — conviction readings carry higher uncertainty.` });

    // ── Valuation ────────────────────────────────────────────────────────────────
    if (t?.pe != null && t.pe > 0 && t.pe < 12)
      items.push({ type: 'strength', text: `P/E of ${t.pe.toFixed(1)}× — deep value territory. Priced below the historical market average.` });
    else if (t?.pe != null && t.pe > 60)
      items.push({ type: 'warning', text: `P/E of ${t.pe.toFixed(1)}× — richly priced. Even small earnings disappointments can cause significant multiple compression.` });

    if (t?.pegRatio != null && t.pegRatio > 0 && t.pegRatio < 0.75)
      items.push({ type: 'strength', text: `PEG ratio ${t.pegRatio.toFixed(2)} — growth at a bargain price. Paying less than 0.75× per unit of projected earnings growth.`, detail: 'PEG < 1 is Peter Lynch\'s classic GARP (Growth At a Reasonable Price) signal. Below 0.75 is rare.' });
    else if (t?.pegRatio != null && t.pegRatio > 3.5)
      items.push({ type: 'warning', text: `PEG of ${t.pegRatio.toFixed(1)} — paying a steep premium for projected growth. Downside risk if growth misses.` });

    // ── EPS growth & surprise ─────────────────────────────────────────────────────
    if (z?.epsCurrentYearEstimate != null && z.epsNextYearEstimate != null && z.epsCurrentYearEstimate > 0) {
      const g = (z.epsNextYearEstimate - z.epsCurrentYearEstimate) / Math.abs(z.epsCurrentYearEstimate);
      if (g >= 0.25)
        items.push({ type: 'strength', text: `EPS consensus projects ${(g * 100).toFixed(0)}% growth next year ($${z.epsCurrentYearEstimate.toFixed(2)} → $${z.epsNextYearEstimate.toFixed(2)}) — strong forward earnings trajectory.` });
      else if (g <= -0.15)
        items.push({ type: 'warning', text: `EPS expected to fall ${(Math.abs(g) * 100).toFixed(0)}% next year — earnings contraction priced in but multiple expansion is unlikely.` });
    }
    if (z?.epsLatestSurprise != null && z.epsLatestSurprise > 0.15)
      items.push({ type: 'strength', text: `Most recent quarter beat estimates by $${z.epsLatestSurprise.toFixed(2)} — upside surprise signals management execution strength.` });
    else if (z?.epsLatestSurprise != null && z.epsLatestSurprise < -0.05)
      items.push({ type: 'warning', text: `Missed estimates by $${Math.abs(z.epsLatestSurprise).toFixed(2)} last quarter — execution concern. Watch for estimate revisions.` });

    // ── Dividend ──────────────────────────────────────────────────────────────────
    if (s.dividendYield != null) {
      const yPct = Number(s.dividendYield) * 100;
      if (yPct >= 3.5 && yPct <= 6)
        items.push({ type: 'strength', text: `Dividend yield of ${yPct.toFixed(1)}% — healthy income with room for payout sustainability.` });
      else if (yPct > 9)
        items.push({ type: 'warning', text: `Yield of ${yPct.toFixed(1)}% is abnormally high — verify the payout is funded from earnings, not capital erosion.` });
    }

    // ── Insider activity ──────────────────────────────────────────────────────────
    if (t?.insiderBuyersCount3M != null && t.insiderBuyersCount3M >= 4)
      items.push({ type: 'strength', text: `${t.insiderBuyersCount3M} distinct insiders made open-market purchases in 90 days — cluster signal. Insiders rarely buy unless they expect price appreciation.`, detail: 'Independent purchases from 4+ insiders suggest coordinated conviction, not diversification or compensation exercise.' });
    else if (t?.insiderBuyersCount3M != null && t.insiderBuyersCount3M >= 3)
      items.push({ type: 'strength', text: `${t.insiderBuyersCount3M} separate insiders bought shares in the last 90 days — cluster buy signal.` });
    else if (t?.insiderSellCount3M != null && t.insiderBuyCount3M != null
             && t.insiderSellCount3M > (t.insiderBuyCount3M ?? 0) * 3 && t.insiderSellCount3M > 4)
      items.push({ type: 'warning', text: `Net insider selling: ${t.insiderSellCount3M} sell vs ${t.insiderBuyCount3M ?? 0} buy transactions in 90 days — insiders are reducing exposure.` });

    // ── Short interest & squeeze potential ───────────────────────────────────────
    if (si != null) {
      const siPct = Number(si) * 100;
      if (siPct >= 30)
        items.push({ type: 'warning', text: `Very high short interest of ${siPct.toFixed(1)}% — strong bearish conviction in the market. Conviction score hard-capped.`, detail: 'Short sellers are betting against this stock with significant conviction. Price could be suppressed until fundamental reversal or short squeeze.' });
      else if (siPct >= 20)
        items.push({ type: 'warning', text: `High short interest of ${siPct.toFixed(1)}% — significant bearish positioning.` });
      else if (siPct >= 15 && momentum != null && momentum >= 65)
        items.push({ type: 'info', text: `Short squeeze setup: ${siPct.toFixed(1)}% short interest combined with strong price momentum — short-covering could amplify upside moves.` });
    }

    // ── Earnings proximity ────────────────────────────────────────────────────────
    if (days != null && days <= 3)
      items.push({ type: 'warning', text: days === 0 ? 'Earnings announced today — extreme short-term volatility possible. The earnings risk penalty is applied to the overall score.' : `${days} day${days !== 1 ? 's' : ''} to earnings — binary event risk elevated. An earnings risk penalty has been applied to the overall score.` });
    else if (days != null && days <= 7)
      items.push({ type: 'info', text: `Earnings in ${days} days — near-term uncertainty window. Plan position sizing accordingly.` });

    // ── Momentum quality callout ──────────────────────────────────────────────────
    if (momentum != null && momentum >= 80 && (rs ?? 0) >= 75)
      items.push({ type: 'strength', text: `Strong momentum across all timeframes — both RS Rating (${rs?.toFixed(0)}) and technical momentum score (${momentum.toFixed(0)}/100) are above thresholds simultaneously.` });
    else if (momentum != null && momentum < 25 && (rs ?? 100) < 35)
      items.push({ type: 'warning', text: 'Broad-based momentum breakdown: both RS Rating and technical momentum signals are weak. Counter-trend buying carries significant timing risk.' });

    // ── Sort: warnings first, then strengths, then info ──────────────────────────
    return [
      ...items.filter(i => i.type === 'warning'),
      ...items.filter(i => i.type === 'strength'),
      ...items.filter(i => i.type === 'info'),
    ];
  });
}
