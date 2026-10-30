# Scoring Engine V2 — Breakdown gewichten (huidig vs. voorgesteld)

Bron huidig: `ScoringEngineV2.cs` (208 leaves, 36 subpillars, 4 pillars).
Bron bewijs: `docs/BacktestResults/LeafAnalysis/leaf_quintile_analysis.csv` (post-fix, 12 weken forward excess return, Level-signalen).
**Alle voorgestelde gewichten zijn voorlopig en nog niet gevalideerd met een backtest.**

Leeswijzer: *Spread* = Q1 minus Q5 excess return (positief = hoge score voorspelt hoger rendement, volgens de oriëntatie in de backtest). *Mono* = monotoniciteit over de quintielen. *N* = aantal observaties.

## 1. Pillars

| Pillar | Huidig | Voorgesteld | Onderbouwing |
|---|---|---|---|
| Foundation | 15% | 15% | Kwartaalfundamentals; zwak maar positief (+1–3% spread op subpillar-niveau). Dient als kwaliteitsanker/gate. |
| Current Signal | 22% | 20% | Gemiddeld zwakste voorspeller; alleen Technical, InvestorCrowd, Composite sterk. Analyst/Options negatief. |
| Signal Momentum | 38% | 30% | Alleen PriceMomentum is sterk. Veel delta-subpillars zijn negatief of ruis (PT-, Score-, Sentiment-momentum). 38% is te veel gewicht voor een pillar waarvan de helft ruis is. |
| Relative Positioning | 25% | 35% | Sterkste pillar in eerdere backtests (+7,5% excess 30d); MomentumRanking is de beste subpillar. |

Let op: MomentumRanking (RP) en PriceMomentum (SM) bevatten deels dezelfde info (bv. `Perf6MRanking` en `PerfHalfYear` zijn identiek in de backtest). Prijsmomentum wordt dus dubbel geteld; de totale impact is ruim 40% van de score.

## 2. Subpillars

### Foundation
| Subpillar | Huidig | Voorgesteld | Spread 12w (gewogen) |
|---|---|---|---|
| Profitability | 35% | 30% | +1,73% |
| RevenueStability | 30% | 30% | +2,14% |
| BalanceSheet | 15% | 25% | +2,96% |
| ShareholderReturns | 15% | 10% | +0,90% |
| CapitalEfficiency | 5% | 5% | +0,82% |

### Current Signal
| Subpillar | Huidig | Voorgesteld | Spread 12w |
|---|---|---|---|
| TechnicalPosition | 11% | 25% | +9,24% |
| EarningsPower | 20% | 18% | +0,98% |
| InvestorCrowd | 11% | 15% | +7,38% |
| CompositeScores | 6% | 10% | +6,49% |
| PriceTarget | 10% | 8% | +2,21% |
| InstitutionalPositioning | 7% | 7% | +1,79% |
| AnalystConsensus | 10% | 5% | -1,96% |
| OptionsFlow | 7% | 4% | -0,65% |
| NewsSentiment | 5% | 3% | -0,15% |
| InsiderPosition | 1% | 3% | geen bruikbaar bewijs (kleine N) |
| ShortInterest | 2% | 2% | -0,07% |
| Valuation | 10% | 0% | alle 8 leaves staan op 0%; het subpillar is dood gewicht |

### Signal Momentum
| Subpillar | Huidig | Voorgesteld | Spread 12w |
|---|---|---|---|
| PriceMomentum | 16% | 40% | +11,59% |
| EarningsMomentum | 17% | 12% | -0,18% |
| ConsensusMomentum | 11% | 10% | +1,42% |
| BreakoutReadiness | 9% | 8% | +0,67% |
| ValuationMomentum | 2% | 5% | +7,71% |
| InstitutionalMomentum | 4% | 5% | +0,52% |
| PriceTargetMomentum | 13% | 5% | -3,72% |
| ScoreMomentum | 7% | 3% | -2,35% |
| InsiderMomentum | 5% | 3% | geen bruikbaar bewijs |
| ShortMomentum | 5% | 3% | -0,28% |
| OptionsMomentum | 3% | 2% | +0,10% |
| SentimentMomentum | 5% | 2% | -1,56% |
| VolumeAccumulation | 2% | 1% | -0,08% |
| PreEarningsVolume | 1% | 1% | geen bruikbaar bewijs (N=38) |

### Relative Positioning
| Subpillar | Huidig | Voorgesteld | Spread 12w |
|---|---|---|---|
| MomentumRanking | 46% | 45% | +13,17% |
| MarketPosition | 16% | 20% | +6,10% |
| QualityRanking | 12% | 12% | +2,06% |
| SectorRelativeStrength | 10% | 10% | +2,19% |
| PeerContagion | 8% | 8% | +1,70% |
| RiskPosition | 8% | 5% | geen bewijs; beta/vol staan al op 0% (inverse signalen), alleen ShortRisk heeft gewicht |

## 3. Leaves per subpillar

Regel voor de voorgestelde leaf-gewichten (mechanisch, binnen het subpillar herverdeeld naar dezelfde som):
- Sterk (spread ≥ 1% en mono ≥ 75%): ×1,5
- Zwak positief (spread ≥ 0,3%): ×1,0
- Ruis (|spread| < 0,3%), te kleine N (< 5.000) of geen bewijs: ×0,5
- Inverse (spread ≤ −0,3%) of huidig 0%: 0 (sterke leaves met 0% krijgen 10% van hun factor om heractivering te laten zien)

De kolom "Voorgesteld" is dus een eerste indicatie en geen definitief gewicht.

### AnalystConsensus
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| AllAnalystConsensus | 0% | 0% | 120394 | +1,72% | 50% | Zwak positief |
| TopAnalystConsensus | 10% | 9% | 0 | - | - | Geen bewijs (12w) |
| QualityWeightedConsensus | 30% | 27% | 0 | - | - | Geen bewijs (12w) |
| QualityWeightedConsensusDelta | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| AllBuyDominance | 8% | 21% | 150262 | +4,47% | 100% | Sterk |
| BestBuyDominance | 12% | 0% | 26202 | -4,13% | 25% | Inverse |
| AllSellAbsence | 24% | 43% | 150262 | +0,58% | 50% | Zwak positief |
| BestSellAbsence | 16% | 0% | 26202 | -7,36% | 50% | Inverse |

### BalanceSheet
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| CurrentRatio | 22% | 22% | 170317 | +3,38% | 75% | Sterk |
| QuickRatio | 38% | 38% | 170317 | +3,46% | 100% | Sterk |
| DebtToEquity | 8% | 8% | 170317 | +2,27% | 75% | Sterk |
| DebtToAssets | 10% | 10% | 170317 | +2,35% | 75% | Sterk |
| InterestCoverage | 0% | 0% | 170317 | +3,67% | 75% | Sterk, nu 0%: heractiveren |
| NetDebtToEbitda | 22% | 22% | 170495 | +2,22% | 75% | Sterk |
| CashConversionCycle | 0% | 0% | 170495 | +2,22% | 75% | Sterk, nu 0%: heractiveren |

### BreakoutReadiness
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| ConsolidationSqueeze | 0% | 0% | 170552 | +0,82% | 50% | Zwak positief |
| NearBreakoutLevel | 0% | 0% | 170553 | -1,50% | 0% | Inverse |
| VolumeSurge3v20 | 0% | 0% | 170552 | +0,50% | 75% | Zwak positief |
| HigherLowsPattern | 35% | 19% | 170553 | -0,27% | 50% | Ruis |
| ObvRising | 25% | 14% | 170553 | -0,01% | 50% | Ruis |
| RelativeStrengthBreakout | 40% | 67% | 170553 | +1,93% | 75% | Sterk |

### CapitalEfficiency
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| AssetTurnover | 0% | 0% | 85799 | +1,28% | 75% | Sterk, nu 0%: heractiveren |
| ReceivablesTurnover | 0% | 0% | 85799 | -0,54% | 25% | Inverse |
| InventoryTurnover | 0% | 0% | 85799 | +2,25% | 50% | Zwak positief |
| FcfOcfRatio | 0% | 0% | 85799 | -1,18% | 50% | Inverse |
| OperatingCfPerShare | 0% | 0% | 85799 | +1,21% | 50% | Zwak positief |
| FreeCashFlowPerShare | 0% | 0% | 85799 | +1,23% | 50% | Zwak positief |
| RdToRevenue | 0% | 0% | 85867 | +4,31% | 75% | Sterk, nu 0%: heractiveren |
| SbcToRevenue | 0% | 0% | 85867 | +0,18% | 75% | Ruis |
| FcfMarginSlope8Q | 55% | 100% | 82656 | +3,72% | 75% | Sterk |
| SbcAdjustedFcfMargin | 45% | 0% | 54627 | -2,72% | 25% | Inverse |

### CompositeScores
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| SmartScore | 45% | 45% | 168810 | +7,23% | 100% | Sterk |
| AiScore | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| ZacksRank | 55% | 55% | 150005 | +5,89% | 75% | Sterk |
| AiFinancialScore | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| AiTechnicalScore | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| AiValuationScore | 0% | 0% | 0 | - | - | Geen bewijs (12w) |

### ConsensusMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| AllBuyTrend | 45% | 71% | 133579 | +1,42% | 75% | Sterk |
| TopBuyTrend | 30% | 16% | 0 | - | - | Geen bewijs (12w) |
| SellDeclineTrend | 0% | 0% | 133579 | -0,88% | 25% | Inverse |
| UpgradeRatio90D | 25% | 13% | 0 | - | - | Geen bewijs (12w) |
| AllBuyCountWeeklyDelta | 0% | 0% | 31364 | -3,79% | 50% | Inverse |
| BestBuyCountWeeklyDelta | 0% | 0% | 25578 | -5,90% | 25% | Inverse |

### EarningsMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| EpsSurpriseTrend | 20% | 21% | 158408 | -0,07% | 50% | Ruis |
| RevenueAcceleration | 35% | 37% | 165910 | -0,27% | 50% | Ruis |
| BeatStreak | 30% | 32% | 169675 | -0,05% | 50% | Ruis |
| EpsBeatMagnitudeTrend | 5% | 11% | 59622 | +0,92% | 50% | Zwak positief |
| RevenueGrowthAccel6Q | 10% | 0% | 21555 | -0,98% | 50% | Inverse |

### EarningsPower
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| EpsBeatRate4Q | 6% | 9% | 158772 | +1,81% | 75% | Sterk |
| EpsBeatRate8Q | 4% | 4% | 159853 | +0,54% | 50% | Zwak positief |
| EpsSurpriseMagnitude4Q | 16% | 16% | 158747 | +0,99% | 75% | Zwak positief |
| RevenueBeatRate4Q | 2% | 3% | 157825 | +3,93% | 75% | Sterk |
| RevenueBeatRate8Q | 2% | 3% | 159239 | +2,63% | 100% | Sterk |
| RevenueSurpriseMagnitude4Q | 14% | 21% | 154918 | +2,76% | 75% | Sterk |
| EpsGrowthYoYLatest | 12% | 12% | 168311 | +1,16% | 50% | Zwak positief |
| EpsGrowthYoYPrior | 4% | 2% | 168220 | -0,15% | 50% | Ruis |
| RevenueGrowthYoYLatest | 6% | 6% | 164474 | +1,24% | 50% | Zwak positief |
| EpsGrowthAcceleration | 0% | 0% | 167045 | +0,85% | 75% | Zwak positief |
| RevenueGrowthAcceleration | 4% | 0% | 163201 | -0,61% | 50% | Inverse |
| ZacksForwardEpsGrowth5Y | 4% | 4% | 150399 | +0,63% | 50% | Zwak positief |
| EpsEstimateConfidence | 0% | 0% | 157816 | -2,27% | 25% | Inverse |
| EpsSurpriseAcceleration | 12% | 6% | 160118 | +0,12% | 50% | Ruis |
| RevenueSurpriseAcceleration | 28% | 28% | 157220 | +0,31% | 50% | Zwak positief |

### InsiderMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| BuyCountAcceleration | 35% | 35% | 0 | - | - | Geen bewijs (12w) |
| SellDeceleration | 30% | 30% | 0 | - | - | Geen bewijs (12w) |
| DollarFlowTrend | 35% | 35% | 0 | - | - | Geen bewijs (12w) |
| TrSnapshotBuyRatio | 0% | 0% | 0 | - | - | Geen bewijs (12w) |

### InsiderPosition
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| NetBuySellRatio3M | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| InformativeBuyRatio | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| BuyDollarMagnitude | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| RecentInsiderBuy30D | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| InsiderConsensus90D | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| InsiderBuyersCount90D | 15% | 15% | 0 | - | - | Geen bewijs (12w) |

### InstitutionalMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| HolderAccumAcceleration | 50% | 33% | 0 | - | - | Geen bewijs (12w) |
| ShareAccumAcceleration | 50% | 67% | 155870 | +0,52% | 25% | Zwak positief |

### InstitutionalPositioning
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| HedgeFundHolderCount | 40% | 46% | 29960 | +1,02% | 25% | Zwak positief |
| HedgeFundNetAccumulation | 25% | 15% | 0 | - | - | Geen bewijs (12w) |
| HedgeFundSharesChange | 0% | 0% | 99347 | -0,81% | 25% | Inverse |
| BuybackSupport | 25% | 29% | 122569 | +3,03% | 50% | Zwak positief |

### InvestorCrowd
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| InvestorScore | 10% | 10% | 136952 | +3,96% | 100% | Sterk |
| InvestorChange7D | 5% | 3% | 136954 | +1,58% | 50% | Zwak positief |
| InvestorChange30D | 15% | 15% | 136954 | +2,83% | 100% | Sterk |
| InvestorHolding | 80% | 81% | 100767 | +9,03% | 100% | Sterk |

### MarketPosition
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| MarketCap | 20% | 20% | 170619 | +6,04% | 75% | Sterk |
| InstitutionalOwnership | 30% | 30% | 170551 | +2,39% | 75% | Sterk |
| CoverageBreadth | 15% | 15% | 170619 | +2,23% | 75% | Sterk |
| CoverageBreadthDelta | 5% | 5% | 170619 | +2,23% | 75% | Sterk |
| RangePosition52W | 30% | 30% | 170619 | +12,44% | 100% | Sterk |

### MomentumRanking
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| RsRating | 20% | 8% | 0 | - | - | Geen bewijs (12w) |
| Momentum12M | 25% | 29% | 170323 | +19,56% | 100% | Sterk |
| Perf6MRanking | 15% | 17% | 170619 | +16,19% | 100% | Sterk |
| PerfRanking | 20% | 23% | 170619 | +13,66% | 100% | Sterk |
| EpsGrowthRanking | 20% | 23% | 30458 | +2,42% | 75% | Sterk |

### NewsSentiment
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| NewsSentimentScore | 14% | 45% | 118626 | +3,93% | 100% | Sterk |
| NewsBuzzRatio | 0% | 0% | 121864 | +0,17% | 50% | Ruis |
| BuzzSentimentDivergence | 12% | 0% | 55758 | -3,49% | 25% | Inverse |
| MediaBullishRatio | 36% | 0% | 59751 | -1,75% | 50% | Inverse |
| MediaBearishAbsence | 10% | 11% | 59751 | +0,22% | 75% | Ruis |
| BloggerBullishRatio | 13% | 28% | 154865 | +2,68% | 50% | Zwak positief |
| BloggerQualityWeighted | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| BloggerConviction | 15% | 16% | 0 | - | - | Geen bewijs (12w) |

### OptionsFlow
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PutCallRatio | 45% | 0% | 24866 | -0,67% | 50% | Inverse |
| ImpliedVolatility | 10% | 100% | 0 | - | - | Geen bewijs (12w) |
| CallDominance | 45% | 0% | 24889 | -0,63% | 50% | Inverse |

### OptionsMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PutCallRatioDecline | 55% | 55% | 13305 | +0,10% | 50% | Ruis |
| IVDecline | 45% | 45% | 0 | - | - | Geen bewijs (12w) |

### PeerContagion
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| SectorPeerReturn5d | 100% | 100% | 170606 | +1,70% | 50% | Zwak positief |

### PreEarningsVolume
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| VolumeAnomaly | 50% | 50% | 28 | +2,61% | 50% | Te kleine N |
| UpDayBias | 25% | 25% | 0 | - | - | Geen bewijs (12w) |
| ProximityBoost | 25% | 25% | 28 | +13,93% | 25% | Te kleine N |

### PriceMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PerfWeek | 5% | 5% | 170619 | +2,33% | 75% | Sterk |
| PerfMonth | 15% | 15% | 170619 | +6,79% | 100% | Sterk |
| PerfQuarter | 18% | 18% | 170619 | +13,66% | 100% | Sterk |
| PerfHalfYear | 20% | 20% | 170619 | +16,19% | 100% | Sterk |
| PerfYear | 22% | 22% | 170598 | +20,47% | 100% | Sterk |
| MomentumAcceleration | 0% | 0% | 170619 | +0,08% | 75% | Ruis |
| RsRating | 20% | 20% | 340326 | +1,29% | 75% | Sterk |

### PriceTarget
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| AvgPriceTargetUpside | 0% | 0% | 83142 | -4,99% | 0% | Inverse |
| TopAnalystPTUpside | 0% | 0% | 25729 | +3,24% | 75% | Sterk, nu 0%: heractiveren |
| HighestPTUpside | 20% | 43% | 27265 | +6,94% | 100% | Sterk |
| PTCoverage | 45% | 32% | 89495 | +0,11% | 50% | Ruis |
| PTConvergence | 35% | 25% | 0 | - | - | Geen bewijs (12w) |

### PriceTargetMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PTDelta | 10% | 0% | 30446 | -5,00% | 0% | Inverse |
| BestPTDelta | 30% | 0% | 14225 | -4,89% | 25% | Inverse |
| UpsideImprovement | 20% | 0% | 30450 | -1,34% | 50% | Inverse |
| PTRaiseRatio30D | 40% | 100% | 0 | - | - | Geen bewijs (12w) |

### Profitability
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| GrossProfitMargin | 0% | 0% | 170317 | +2,27% | 75% | Sterk, nu 0%: heractiveren |
| OperatingProfitMargin | 0% | 0% | 170317 | +2,80% | 100% | Sterk, nu 0%: heractiveren |
| NetProfitMargin | 5% | 9% | 170317 | +3,45% | 100% | Sterk |
| EbitdaMargin | 0% | 0% | 170317 | +2,27% | 75% | Sterk, nu 0%: heractiveren |
| EbitMargin | 0% | 0% | 170317 | +2,46% | 100% | Sterk, nu 0%: heractiveren |
| ReturnOnEquity | 0% | 0% | 170495 | +3,36% | 100% | Sterk, nu 0%: heractiveren |
| ReturnOnAssets | 0% | 0% | 170495 | +4,16% | 75% | Sterk, nu 0%: heractiveren |
| ReturnOnInvestedCapital | 0% | 0% | 170495 | +3,65% | 75% | Sterk, nu 0%: heractiveren |
| ReturnOnCapitalEmployed | 0% | 0% | 170495 | +3,57% | 75% | Sterk, nu 0%: heractiveren |
| ReturnOnTangibleAssets | 0% | 0% | 170495 | +3,01% | 75% | Sterk, nu 0%: heractiveren |
| FreeCashFlowYield | 0% | 0% | 170495 | +2,22% | 75% | Sterk, nu 0%: heractiveren |
| IncomeQuality | 8% | 14% | 340990 | +2,22% | 75% | Sterk |
| EpsCurveShape | 21% | 25% | 85669 | +2,63% | 50% | Zwak positief |
| GrossMarginTrend | 21% | 25% | 7934 | +3,79% | 50% | Zwak positief |
| SgaToRevenueTrend | 21% | 0% | 5900 | -3,78% | 25% | Inverse |
| NetMarginSlope8Q | 24% | 28% | 76448 | +3,43% | 50% | Zwak positief |

### QualityRanking
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| FundamentalScore | 14% | 19% | 164469 | +2,47% | 75% | Sterk |
| RoeQuality | 0% | 0% | 170495 | +3,03% | 75% | Sterk, nu 0%: heractiveren |
| MarginRanking | 37% | 49% | 170317 | +2,82% | 100% | Sterk |
| IncomeQuality | 19% | 8% | 0 | - | - | Geen bewijs (12w) |
| EarningsConsistency | 23% | 20% | 159811 | +0,58% | 50% | Zwak positief |
| PiotroskiScore | 4% | 2% | 0 | - | - | Geen bewijs (12w) |
| QuarterlyRoeTrend | 3% | 1% | 0 | - | - | Geen bewijs (12w) |

### RevenueStability
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| RevenuePerShare | 0% | 0% | 166093 | +1,24% | 50% | Zwak positief |
| RevenuePerShareGrowth4Q | 25% | 45% | 166145 | +8,28% | 100% | Sterk |
| SegmentCount | 10% | 12% | 90423 | +0,55% | 25% | Zwak positief |
| SegmentConcentrationHHI | 15% | 18% | 90423 | +0,46% | 50% | Zwak positief |
| TopSegmentDependency | 15% | 18% | 90423 | +0,79% | 50% | Zwak positief |
| SegmentRevenueConsistency | 10% | 6% | 0 | - | - | Geen bewijs (12w) |
| RevenueCagr5Y | 25% | 0% | 8335 | -1,55% | 50% | Inverse |

### RiskPosition
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| BetaRisk | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| DebtRisk | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| ShortRisk | 100% | 100% | 0 | - | - | Geen bewijs (12w) |
| VolatilityRisk | 0% | 0% | 0 | - | - | Geen bewijs (12w) |

### ScoreMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| SmartScoreDelta | 20% | 33% | 35003 | +0,29% | 50% | Ruis |
| AiScoreDelta | 0% | 0% | 33978 | +3,15% | 75% | Sterk, nu 0%: heractiveren |
| ZacksRankDelta | 10% | 17% | 30981 | -0,25% | 75% | Ruis |
| TechnicalScoreDelta | 30% | 0% | 33978 | -6,40% | 50% | Inverse |
| SmartScoreWeeklyDelta | 30% | 50% | 35027 | -0,05% | 50% | Ruis |
| ZacksRankWeeklyDelta | 10% | 0% | 31081 | -4,47% | 50% | Inverse |

### SectorRelativeStrength
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| RelStr5d | 20% | 31% | 170606 | +2,29% | 75% | Sterk |
| RelStr10d | 25% | 26% | 170592 | +2,36% | 50% | Zwak positief |
| RelStr20d | 30% | 31% | 170553 | +1,97% | 50% | Zwak positief |
| RsTrend | 25% | 13% | 0 | - | - | Geen bewijs (12w) |

### SentimentMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| SentimentVelocity14D | 55% | 0% | 22843 | -0,59% | 50% | Inverse |
| BuzzDelta | 45% | 0% | 23423 | -2,74% | 25% | Inverse |
| InvestorFlowDelta | 0% | 0% | 23079 | -4,53% | 0% | Inverse |
| BuzzRatioLevel | 0% | 0% | 26726 | -3,50% | 25% | Inverse |

### ShareholderReturns
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| DividendYield | 0% | 0% | 114000 | -0,76% | 25% | Inverse |
| DividendConsistency | 10% | 0% | 114079 | -0,84% | 50% | Inverse |
| DividendGrowth | 20% | 29% | 106930 | +0,38% | 50% | Zwak positief |
| BuybackPresence | 35% | 50% | 128481 | +3,22% | 50% | Zwak positief |
| BuybackMagnitude | 15% | 21% | 128481 | +1,00% | 50% | Zwak positief |
| ShareholdersEquityPerShare | 0% | 0% | 159324 | +2,93% | 50% | Zwak positief |
| TangibleBookPerShare | 0% | 0% | 159324 | +4,65% | 75% | Sterk, nu 0%: heractiveren |
| NetIncomePerShare | 0% | 0% | 159324 | +4,09% | 100% | Sterk, nu 0%: heractiveren |
| DilutionRate | 20% | 0% | 83688 | -1,85% | 25% | Inverse |

### ShortInterest
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| ShortFloat | 50% | 50% | 0 | - | - | Geen bewijs (12w) |
| DaysToCover | 40% | 40% | 169131 | -0,10% | 50% | Ruis |
| ShortVolumeRatio5D | 10% | 10% | 139617 | +0,08% | 75% | Ruis |

### ShortMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| ShortVolumeRatioTrend | 30% | 100% | 137497 | +0,06% | 50% | Ruis |
| FinraShortChange | 70% | 0% | 169131 | -0,43% | 50% | Inverse |
| FinraShortChangeAcceleration | 0% | 0% | 168085 | -0,07% | 50% | Ruis |

### TechnicalPosition
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PriceVsSma20 | 15% | 17% | 170619 | +6,29% | 100% | Sterk |
| PriceVsSma50 | 18% | 20% | 170619 | +9,59% | 100% | Sterk |
| PriceVsSma200 | 18% | 20% | 170619 | +17,51% | 100% | Sterk |
| RsiPosition | 18% | 20% | 170619 | +4,37% | 100% | Sterk |
| FiftyTwoWeekRangePosition | 16% | 18% | 170169 | +16,46% | 100% | Sterk |
| VolumeVsAverage | 15% | 6% | 170619 | -0,01% | 50% | Ruis |

### Valuation
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PeAttractiveness | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| ForwardPeAttractiveness | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| PegRatio | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| PriceToSales | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| PriceToBook | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| PriceToFcf | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| EvToEbitda | 0% | 0% | 0 | - | - | Geen bewijs (12w) |
| EarningsYield | 0% | 0% | 0 | - | - | Geen bewijs (12w) |

### ValuationMomentum
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| PeCompression | 50% | 50% | 20126 | +7,35% | 75% | Sterk |
| ForwardPeCompression | 50% | 50% | 22186 | +8,07% | 75% | Sterk |

### VolumeAccumulation
| Leaf | Huidig | Voorgesteld | N (12w) | Spread 12w | Mono | Oordeel |
|---|---|---|---|---|---|---|
| ObvSlopeNorm | 25% | 25% | 170593 | -0,05% | 25% | Ruis |
| RelativeVolume5v20 | 0% | 0% | 170592 | +0,56% | 75% | Zwak positief |
| UpVolumeDominance | 30% | 30% | 170593 | -0,12% | 25% | Ruis |


## 4. Waarom deze weging / wat blijkt uit het bewijs

- **Sterk bewezen**: prijsmomentum (PerfYear, Momentum12M, PerfHalfYear), PriceVsSma200, FiftyTwoWeekRangePosition, RangePosition52W. Spread ruim boven 4% op 12w, mono 100%, N > 170k. Deze verdienen het meeste gewicht.
- **Zwak positief**: fundamentals (RevenuePerShareGrowth, BalanceSheet), InvestorHolding, SmartScore. Nuttig als kwaliteitsfilter, niet als hoofdsignaal.
- **Inverse of ruis**: PriceTargetMomentum, ScoreMomentum, SentimentMomentum, AnalystConsensus, OptionsFlow. Negatieve spread op 12w, dus gewicht omlaag of leaf omkeren.
- **Niet te beoordelen**: leaves met N < 5.000 (ProximityBoost, VolumeAnomaly, RecentInsiderBuy30D, UpgradeRatio90D). De hoge spreads zijn kleine-steekproefruis; geen gewicht verhogen.
- **Datakwaliteit**: provider-data (TipRanks, Zacks, Finviz e.d.) is grotendeels in 2026 backfilled, dus niet point-in-time. Alleen prijsgebaseerde leaves zijn betrouwbaar retrospectief te valideren. Bewijs voor provider-leaves is dus optimistischer of onbetrouwbaar.
- **Dubbeltelling**: MomentumRanking en PriceMomentum meten vrijwel hetzelfde. Overweeg samenvoegen.
- **EarlyTrend-experiment**: alleen Ret12m1 gaf een klein, stabiel richtingssignaal (niet in 2022). Dat ondersteunt meer gewicht voor 12M-momentum, niet voor nieuwe specifieke features.
- **Beperkingen**: spread is Q1-Q5 op excess return, zonder correctie voor volatiliteit of overlap; N per horizon verschilt; voorgestelde gewichten zijn mechanisch afgeleid en moeten via een regressie-backtest (train/test, per jaar) bevestigd worden voordat de code wijzigt.
