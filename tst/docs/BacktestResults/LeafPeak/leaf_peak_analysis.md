# Leaf peak analysis

Weekly cross-sectional rank IC against the excess peak price (vs SPY). Norm = volatility-neutral; Residual = after removing 12m-1m momentum and 60d volatility.

## Peak3to5w — Level

| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| SignalMomentum.PriceMomentum.PerfYear | 73 | +0.227 | +0.213 | 6.3 | +0.225 | 7.1 | +0.161 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Momentum12M | 73 | +0.209 | +0.202 | 7.4 | +0.207 | 6.6 | +0.158 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.FiftyTwoWeekRangePosition | 73 | +0.162 | +0.166 | 5.4 | +0.177 | 5.8 | +0.152 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma200 | 73 | +0.169 | +0.165 | 4.8 | +0.168 | 5.1 | +0.138 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Perf6MRanking | 73 | +0.152 | +0.150 | 4.1 | +0.156 | 4.7 | +0.129 | 1.00 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfHalfYear | 73 | +0.152 | +0.150 | 4.1 | +0.156 | 4.7 | +0.129 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.PerfRanking | 73 | +0.123 | +0.118 | 3.4 | +0.119 | 3.6 | +0.098 | 1.00 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfQuarter | 73 | +0.123 | +0.118 | 3.4 | +0.119 | 3.6 | +0.098 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MarketPosition.RangePosition52W | 73 | +0.100 | +0.117 | 3.6 | +0.153 | 5.3 | +0.132 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.InvestorCrowd.InvestorHolding | 73 | +0.125 | +0.110 | 5.4 | +0.077 | 4.7 | +0.067 | 0.59 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma50 | 73 | +0.098 | +0.089 | 2.3 | +0.077 | 2.3 | +0.058 | 1.00 | 3/3 | 3 | Kandidaat |
| CurrentSignal.CompositeScores.SmartScore | 73 | +0.082 | +0.076 | 5.3 | +0.069 | 4.7 | +0.055 | 0.99 | 3/3 | 3 | Sterk |
| Foundation.RevenueStability.RevenuePerShareGrowth4Q | 73 | +0.077 | +0.068 | 4.6 | +0.055 | 4.6 | +0.030 | 0.97 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfMonth | 73 | +0.073 | +0.062 | 1.6 | +0.047 | 1.4 | +0.026 | 1.00 | 3/3 | 0 | Ruis |
| CurrentSignal.CompositeScores.ZacksRank | 73 | +0.055 | +0.059 | 4.8 | +0.058 | 5.4 | +0.052 | 0.88 | 3/3 | 3 | Sterk |
| SignalMomentum.ScoreMomentum.AiScoreDelta | 11 | +0.054 | +0.058 | 3.0 | +0.046 | 2.0 | +0.027 | 0.96 | 1/1 | 3 | Kandidaat |
| Foundation.ShareholderReturns.TangibleBookPerShare | 73 | +0.046 | +0.057 | 3.4 | +0.063 | 5.1 | +0.073 | 0.93 | 3/3 | 3 | Sterk |
| CurrentSignal.AnalystConsensus.AllBuyDominance | 73 | +0.065 | +0.053 | 3.4 | +0.032 | 3.6 | +0.023 | 0.88 | 3/3 | 3 | Sterk |
| SignalMomentum.ValuationMomentum.ForwardPeCompression | 7 | +0.035 | +0.046 | 1.2 | +0.030 | 0.7 | +0.061 | 0.84 | 1/1 | 0 | Ruis |
| CurrentSignal.TechnicalPosition.PriceVsSma20 | 73 | +0.054 | +0.046 | 1.4 | +0.036 | 1.2 | +0.023 | 1.00 | 2/3 | 0 | Ruis |
| CurrentSignal.NewsSentiment.NewsSentimentScore | 73 | +0.044 | +0.045 | 5.5 | +0.042 | 5.4 | +0.037 | 0.70 | 3/3 | 3 | Sterk |
| Foundation.BalanceSheet.CurrentRatio | 73 | +0.061 | +0.041 | 2.3 | +0.020 | 2.3 | +0.004 | 1.00 | 3/3 | 3 | Kandidaat |
| CurrentSignal.EarningsPower.ZacksForwardEpsGrowth5Y | 73 | +0.061 | +0.041 | 1.5 | +0.007 | 0.5 | -0.007 | 0.88 | 3/3 | 0 | VolatilityProxy |
| Foundation.ShareholderReturns.NetIncomePerShare | 73 | +0.026 | +0.041 | 2.2 | +0.056 | 5.7 | +0.045 | 0.93 | 3/3 | 3 | Kandidaat |
| CurrentSignal.TechnicalPosition.RsiPosition | 73 | +0.037 | +0.039 | 1.6 | +0.039 | 1.6 | +0.037 | 1.00 | 1/3 | 0 | Ruis |

## Peak3to5w — Delta

| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| SignalMomentum.PriceTargetMomentum.PTDelta | 7 | +0.081 | +0.067 | 2.7 | +0.071 | 3.0 | +0.055 | 0.85 | 1/1 | 2 | Kandidaat |
| RelativePositioning.MomentumRanking.Momentum12M | 10 | +0.061 | +0.064 | 1.1 | +0.035 | 0.7 | +0.015 | 1.00 | 1/1 | 0 | Ruis |
| CurrentSignal.AnalystConsensus.AllAnalystConsensus | 51 | +0.054 | +0.052 | 4.8 | +0.050 | 4.8 | +0.040 | 0.83 | 3/3 | 3 | Sterk |
| CurrentSignal.InvestorCrowd.InvestorHolding | 11 | +0.050 | +0.043 | 0.9 | -0.006 | -0.2 | -0.003 | 0.59 | 1/1 | 0 | Ruis |
| SignalMomentum.ScoreMomentum.AiScoreDelta | 7 | +0.043 | +0.042 | 1.3 | +0.037 | 1.1 | +0.020 | 0.96 | 1/1 | 2 | Ruis |
| CurrentSignal.OptionsFlow.PutCallRatio | 7 | +0.035 | +0.041 | 1.4 | +0.038 | 1.2 | +0.010 | 0.57 | 1/1 | 0 | Ruis |
| Foundation.Profitability.SgaToRevenueTrend | 16 | +0.036 | +0.041 | 0.9 | +0.000 | 0.0 | +0.018 | 0.05 | 1/2 | 0 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorChange30D | 11 | +0.042 | +0.037 | 1.5 | +0.025 | 1.1 | +0.023 | 0.80 | 1/1 | 0 | Ruis |
| CurrentSignal.CompositeScores.ZacksRank | 11 | +0.026 | +0.032 | 1.5 | +0.028 | 1.3 | +0.018 | 0.88 | 1/1 | 0 | Ruis |
| CurrentSignal.NewsSentiment.MediaBearishAbsence | 27 | +0.034 | +0.032 | 2.4 | +0.029 | 2.4 | +0.041 | 0.68 | 1/1 | 1 | Kandidaat |
| CurrentSignal.InvestorCrowd.InvestorChange7D | 11 | +0.029 | +0.030 | 1.3 | +0.015 | 0.9 | +0.006 | 0.80 | 1/1 | 1 | Ruis |
| RelativePositioning.MarketPosition.CoverageBreadth | 8 | +0.025 | +0.029 | 1.2 | +0.015 | 0.8 | -0.018 | 1.00 | 1/1 | 0 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorScore | 11 | +0.031 | +0.029 | 1.1 | +0.015 | 0.8 | +0.015 | 0.80 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.SegmentConcentrationHHI | 73 | +0.025 | +0.026 | 4.0 | +0.026 | 4.1 | +0.025 | 0.53 | 3/3 | 3 | Sterk |
| CurrentSignal.CompositeScores.SmartScore | 11 | +0.023 | +0.024 | 2.6 | +0.021 | 1.8 | +0.017 | 0.99 | 1/1 | 1 | MomentumProxy |
| SignalMomentum.ScoreMomentum.ZacksRankDelta | 7 | +0.020 | +0.022 | 1.0 | +0.016 | 0.7 | +0.024 | 0.88 | 1/1 | 0 | Ruis |
| CurrentSignal.OptionsFlow.CallDominance | 8 | +0.006 | +0.022 | 0.8 | +0.011 | 0.3 | -0.021 | 0.50 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.TopSegmentDependency | 73 | +0.020 | +0.020 | 3.3 | +0.021 | 3.4 | +0.021 | 0.53 | 3/3 | 2 | Sterk |
| SignalMomentum.ConsensusMomentum.AllBuyTrend | 50 | +0.021 | +0.020 | 2.2 | +0.022 | 2.8 | +0.016 | 1.00 | 2/2 | 1 | Kandidaat |
| CurrentSignal.NewsSentiment.NewsSentimentScore | 11 | +0.015 | +0.018 | 1.0 | +0.011 | 0.7 | -0.003 | 0.68 | 1/1 | 0 | Ruis |
| CurrentSignal.NewsSentiment.BloggerBullishRatio | 11 | +0.020 | +0.016 | 1.2 | +0.014 | 1.0 | +0.025 | 0.91 | 1/1 | 0 | Ruis |
| SignalMomentum.EarningsMomentum.RevenueGrowthAccel6Q | 73 | +0.013 | +0.016 | 1.2 | +0.008 | 0.7 | +0.002 | 0.11 | 2/3 | 0 | Ruis |
| SignalMomentum.ConsensusMomentum.SellDeclineTrend | 50 | +0.015 | +0.014 | 2.6 | +0.017 | 3.2 | +0.011 | 1.00 | 2/2 | 1 | Kandidaat |
| RelativePositioning.MarketPosition.CoverageBreadthDelta | 8 | +0.006 | +0.013 | 0.6 | +0.003 | 0.2 | +0.004 | 1.00 | 1/1 | 0 | Ruis |
| Foundation.CapitalEfficiency.FcfMarginSlope8Q | 73 | +0.013 | +0.013 | 1.6 | +0.014 | 1.9 | +0.015 | 0.48 | 3/3 | 0 | Ruis |

## Peak7to9w — Level

| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| SignalMomentum.PriceMomentum.PerfYear | 72 | +0.296 | +0.290 | 6.6 | +0.318 | 8.0 | +0.217 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Momentum12M | 72 | +0.280 | +0.275 | 7.3 | +0.294 | 7.5 | +0.215 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.FiftyTwoWeekRangePosition | 72 | +0.232 | +0.230 | 5.4 | +0.251 | 6.0 | +0.199 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma200 | 72 | +0.235 | +0.228 | 4.8 | +0.238 | 5.2 | +0.184 | 1.00 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfHalfYear | 72 | +0.214 | +0.208 | 4.2 | +0.221 | 4.8 | +0.169 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Perf6MRanking | 72 | +0.214 | +0.208 | 4.2 | +0.221 | 4.8 | +0.169 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MarketPosition.RangePosition52W | 72 | +0.175 | +0.171 | 4.2 | +0.223 | 5.7 | +0.179 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.PerfRanking | 72 | +0.173 | +0.167 | 3.5 | +0.170 | 3.7 | +0.135 | 1.00 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfQuarter | 72 | +0.173 | +0.167 | 3.5 | +0.170 | 3.7 | +0.135 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.InvestorCrowd.InvestorHolding | 72 | +0.138 | +0.136 | 6.0 | +0.100 | 5.3 | +0.093 | 0.59 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma50 | 72 | +0.122 | +0.119 | 2.5 | +0.108 | 2.4 | +0.078 | 1.00 | 3/3 | 3 | Kandidaat |
| CurrentSignal.CompositeScores.SmartScore | 72 | +0.110 | +0.101 | 5.9 | +0.097 | 5.9 | +0.075 | 0.99 | 3/3 | 3 | Sterk |
| SignalMomentum.ValuationMomentum.ForwardPeCompression | 6 | +0.099 | +0.094 | 1.5 | +0.097 | 1.5 | +0.060 | 0.84 | 1/1 | 0 | Ruis |
| SignalMomentum.ValuationMomentum.PeCompression | 6 | +0.100 | +0.092 | 1.2 | +0.089 | 1.2 | +0.049 | 0.76 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.RevenuePerShareGrowth4Q | 72 | +0.094 | +0.091 | 7.3 | +0.076 | 7.7 | +0.041 | 0.97 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfMonth | 72 | +0.088 | +0.086 | 1.9 | +0.069 | 1.7 | +0.040 | 1.00 | 3/3 | 0 | Ruis |
| CurrentSignal.CompositeScores.ZacksRank | 72 | +0.079 | +0.080 | 5.4 | +0.081 | 6.4 | +0.071 | 0.88 | 3/3 | 3 | Sterk |
| Foundation.ShareholderReturns.TangibleBookPerShare | 72 | +0.076 | +0.079 | 4.9 | +0.089 | 7.6 | +0.097 | 0.93 | 3/3 | 3 | Sterk |
| CurrentSignal.PriceTarget.HighestPTUpside | 8 | +0.111 | +0.078 | 1.0 | +0.062 | 0.8 | -0.014 | 0.88 | 1/1 | 1 | Ruis |
| CurrentSignal.PriceTarget.TopAnalystPTUpside | 8 | +0.100 | +0.075 | 0.9 | +0.054 | 0.7 | -0.007 | 0.83 | 1/1 | 1 | Ruis |
| CurrentSignal.AnalystConsensus.AllBuyDominance | 72 | +0.072 | +0.068 | 4.7 | +0.044 | 5.3 | +0.034 | 0.88 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma20 | 72 | +0.066 | +0.065 | 1.7 | +0.053 | 1.5 | +0.035 | 1.00 | 2/3 | 0 | Ruis |
| SignalMomentum.ScoreMomentum.AiScoreDelta | 10 | +0.056 | +0.064 | 3.2 | +0.052 | 2.2 | +0.039 | 0.96 | 1/1 | 3 | Sterk |
| Foundation.ShareholderReturns.NetIncomePerShare | 72 | +0.063 | +0.063 | 3.2 | +0.082 | 8.3 | +0.056 | 0.93 | 3/3 | 3 | Sterk |
| CurrentSignal.NewsSentiment.NewsSentimentScore | 72 | +0.060 | +0.059 | 6.2 | +0.056 | 6.7 | +0.051 | 0.70 | 3/3 | 3 | Sterk |

## Peak7to9w — Delta

| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| SignalMomentum.ScoreMomentum.AiScoreDelta | 6 | +0.062 | +0.058 | 2.1 | +0.040 | 1.2 | +0.024 | 0.97 | 1/1 | 2 | MomentumProxy |
| SignalMomentum.PriceTargetMomentum.PTDelta | 6 | +0.060 | +0.056 | 2.4 | +0.032 | 1.9 | +0.050 | 0.85 | 1/1 | 2 | MomentumProxy |
| Foundation.Profitability.SgaToRevenueTrend | 16 | +0.041 | +0.049 | 1.1 | +0.011 | 0.5 | +0.024 | 0.05 | 1/2 | 0 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorChange30D | 10 | +0.050 | +0.048 | 1.8 | +0.040 | 1.6 | +0.031 | 0.80 | 1/1 | 0 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorScore | 10 | +0.038 | +0.042 | 1.7 | +0.035 | 1.5 | +0.021 | 0.80 | 1/1 | 0 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorChange7D | 10 | +0.036 | +0.042 | 3.0 | +0.025 | 1.7 | +0.029 | 0.80 | 1/1 | 1 | MomentumProxy |
| CurrentSignal.InvestorCrowd.InvestorHolding | 10 | +0.040 | +0.040 | 0.8 | -0.005 | -0.2 | +0.010 | 0.59 | 1/1 | 0 | Ruis |
| SignalMomentum.SentimentMomentum.InvestorFlowDelta | 6 | +0.038 | +0.039 | 1.3 | +0.029 | 1.0 | +0.043 | 0.56 | 1/1 | 0 | Ruis |
| CurrentSignal.AnalystConsensus.AllAnalystConsensus | 51 | +0.041 | +0.037 | 3.1 | +0.036 | 3.3 | +0.038 | 0.83 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Momentum12M | 9 | +0.028 | +0.032 | 0.4 | +0.018 | 0.3 | +0.031 | 1.00 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.SegmentConcentrationHHI | 72 | +0.029 | +0.029 | 4.5 | +0.029 | 4.8 | +0.028 | 0.53 | 3/3 | 3 | Sterk |
| CurrentSignal.NewsSentiment.MediaBullishRatio | 26 | +0.030 | +0.028 | 3.0 | +0.024 | 2.4 | +0.035 | 0.67 | 1/1 | 1 | EenVenster |
| CurrentSignal.CompositeScores.SmartScore | 10 | +0.018 | +0.025 | 1.3 | +0.019 | 0.9 | +0.021 | 0.99 | 1/1 | 1 | Ruis |
| Foundation.RevenueStability.TopSegmentDependency | 72 | +0.024 | +0.023 | 3.4 | +0.023 | 3.7 | +0.023 | 0.53 | 3/3 | 2 | Sterk |
| CurrentSignal.NewsSentiment.MediaBearishAbsence | 26 | +0.025 | +0.023 | 1.7 | +0.020 | 1.6 | +0.030 | 0.67 | 1/1 | 1 | Ruis |
| SignalMomentum.ScoreMomentum.ZacksRankDelta | 6 | +0.025 | +0.023 | 1.0 | +0.015 | 0.6 | +0.032 | 0.88 | 1/1 | 0 | Ruis |
| SignalMomentum.ScoreMomentum.ZacksRankWeeklyDelta | 6 | +0.013 | +0.018 | 1.2 | +0.015 | 1.2 | +0.017 | 0.88 | 1/1 | 0 | Ruis |
| CurrentSignal.OptionsFlow.PutCallRatio | 6 | +0.022 | +0.017 | 0.6 | +0.009 | 0.2 | -0.004 | 0.57 | 1/1 | 0 | Ruis |
| SignalMomentum.PriceMomentum.RsRating | 72 | +0.013 | +0.017 | 0.8 | +0.011 | 0.7 | +0.008 | 1.00 | 2/3 | 0 | Ruis |
| RelativePositioning.MomentumRanking.RsRating | 72 | +0.013 | +0.017 | 0.8 | +0.011 | 0.7 | +0.008 | 1.00 | 2/3 | 0 | Ruis |
| SignalMomentum.VolumeAccumulation.ObvSlopeNorm | 72 | +0.014 | +0.016 | 1.0 | +0.012 | 0.9 | +0.004 | 1.00 | 2/3 | 0 | Ruis |
| SignalMomentum.VolumeAccumulation.UpVolumeDominance | 72 | +0.013 | +0.016 | 0.9 | +0.010 | 0.7 | +0.003 | 1.00 | 2/3 | 0 | Ruis |
| CurrentSignal.CompositeScores.ZacksRank | 10 | +0.012 | +0.016 | 1.5 | +0.014 | 1.2 | +0.017 | 0.88 | 1/1 | 0 | Ruis |
| RelativePositioning.MarketPosition.CoverageBreadth | 7 | +0.021 | +0.015 | 1.4 | +0.013 | 0.8 | -0.005 | 1.00 | 1/1 | 0 | Ruis |
| SignalMomentum.ConsensusMomentum.AllBuyTrend | 49 | +0.016 | +0.015 | 1.6 | +0.017 | 2.1 | +0.015 | 1.00 | 1/2 | 1 | Ruis |

## Peak10to15w — Level

| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| SignalMomentum.PriceMomentum.PerfYear | 69 | +0.384 | +0.375 | 5.4 | +0.401 | 6.1 | +0.287 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Momentum12M | 69 | +0.361 | +0.354 | 5.6 | +0.381 | 6.0 | +0.284 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.FiftyTwoWeekRangePosition | 69 | +0.286 | +0.289 | 3.9 | +0.314 | 4.4 | +0.263 | 1.00 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma200 | 69 | +0.294 | +0.289 | 3.5 | +0.302 | 3.8 | +0.247 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MomentumRanking.Perf6MRanking | 69 | +0.269 | +0.266 | 3.1 | +0.284 | 3.5 | +0.230 | 1.00 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfHalfYear | 69 | +0.269 | +0.266 | 3.1 | +0.284 | 3.5 | +0.230 | 1.00 | 3/3 | 3 | Sterk |
| RelativePositioning.MarketPosition.RangePosition52W | 69 | +0.207 | +0.209 | 3.0 | +0.273 | 4.1 | +0.239 | 1.00 | 3/3 | 3 | Kandidaat |
| SignalMomentum.PriceMomentum.PerfQuarter | 69 | +0.212 | +0.208 | 2.6 | +0.212 | 2.7 | +0.182 | 1.00 | 3/3 | 3 | Kandidaat |
| RelativePositioning.MomentumRanking.PerfRanking | 69 | +0.212 | +0.208 | 2.6 | +0.212 | 2.7 | +0.182 | 1.00 | 3/3 | 3 | Kandidaat |
| CurrentSignal.InvestorCrowd.InvestorHolding | 69 | +0.181 | +0.177 | 5.2 | +0.135 | 4.3 | +0.124 | 0.59 | 3/3 | 3 | Sterk |
| CurrentSignal.PriceTarget.HighestPTUpside | 7 | +0.168 | +0.139 | 3.1 | +0.108 | 2.7 | +0.009 | 0.88 | 1/1 | 1 | EenVenster |
| CurrentSignal.TechnicalPosition.PriceVsSma50 | 69 | +0.142 | +0.138 | 2.0 | +0.126 | 1.9 | +0.086 | 1.00 | 3/3 | 3 | MomentumProxy |
| CurrentSignal.CompositeScores.SmartScore | 69 | +0.141 | +0.132 | 4.6 | +0.128 | 4.8 | +0.098 | 0.99 | 3/3 | 3 | Sterk |
| CurrentSignal.PriceTarget.TopAnalystPTUpside | 7 | +0.152 | +0.127 | 2.6 | +0.094 | 2.3 | +0.010 | 0.83 | 1/1 | 1 | Kandidaat |
| Foundation.RevenueStability.RevenuePerShareGrowth4Q | 69 | +0.126 | +0.122 | 8.3 | +0.106 | 8.0 | +0.052 | 0.97 | 3/3 | 3 | Sterk |
| SignalMomentum.ValuationMomentum.ForwardPeCompression | 6 | +0.111 | +0.104 | 1.8 | +0.104 | 1.8 | +0.076 | 0.84 | 1/1 | 0 | VolatilityProxy |
| CurrentSignal.CompositeScores.ZacksRank | 69 | +0.100 | +0.103 | 5.0 | +0.106 | 6.3 | +0.098 | 0.88 | 3/3 | 3 | Sterk |
| SignalMomentum.ValuationMomentum.PeCompression | 6 | +0.111 | +0.101 | 1.6 | +0.098 | 1.6 | +0.067 | 0.76 | 1/1 | 0 | Ruis |
| Foundation.ShareholderReturns.TangibleBookPerShare | 69 | +0.091 | +0.099 | 4.0 | +0.112 | 5.8 | +0.130 | 0.93 | 3/3 | 3 | Sterk |
| SignalMomentum.PriceMomentum.PerfMonth | 69 | +0.099 | +0.095 | 1.6 | +0.077 | 1.4 | +0.032 | 1.00 | 3/3 | 0 | Ruis |
| CurrentSignal.AnalystConsensus.AllBuyDominance | 69 | +0.094 | +0.086 | 4.1 | +0.056 | 4.6 | +0.039 | 0.88 | 3/3 | 3 | Sterk |
| Foundation.ShareholderReturns.NetIncomePerShare | 69 | +0.074 | +0.080 | 2.8 | +0.108 | 7.5 | +0.078 | 0.93 | 3/3 | 3 | Kandidaat |
| CurrentSignal.NewsSentiment.NewsSentimentScore | 69 | +0.073 | +0.073 | 5.0 | +0.071 | 5.5 | +0.065 | 0.70 | 3/3 | 3 | Sterk |
| CurrentSignal.TechnicalPosition.PriceVsSma20 | 69 | +0.070 | +0.068 | 1.2 | +0.055 | 1.1 | +0.024 | 1.00 | 2/3 | 0 | Ruis |
| Foundation.BalanceSheet.CurrentRatio | 69 | +0.079 | +0.068 | 3.3 | +0.039 | 4.0 | +0.006 | 1.00 | 3/3 | 3 | Sterk |

## Peak10to15w — Delta

| Leaf | Weeks | IcRaw | IcNorm | tNorm | IcRes | tRes | IcDD | Cov | Periods+ | Win | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| SignalMomentum.ScoreMomentum.AiScoreDelta | 6 | +0.044 | +0.047 | 2.4 | +0.032 | 1.4 | +0.027 | 0.96 | 1/1 | 2 | MomentumProxy |
| CurrentSignal.OptionsFlow.PutCallRatio | 6 | +0.045 | +0.041 | 0.9 | +0.038 | 0.7 | +0.010 | 0.46 | 1/1 | 0 | Ruis |
| CurrentSignal.AnalystConsensus.AllAnalystConsensus | 48 | +0.039 | +0.033 | 2.3 | +0.032 | 2.5 | +0.039 | 0.83 | 3/3 | 3 | Kandidaat |
| CurrentSignal.NewsSentiment.MediaBullishRatio | 23 | +0.027 | +0.026 | 2.0 | +0.016 | 1.2 | +0.032 | 0.67 | 1/1 | 1 | VolatilityProxy |
| SignalMomentum.PriceTargetMomentum.UpsideImprovement | 6 | +0.019 | +0.023 | 0.3 | +0.040 | 0.7 | +0.017 | 0.85 | 1/1 | 0 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorChange30D | 8 | +0.024 | +0.023 | 0.7 | +0.021 | 0.7 | +0.027 | 0.80 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.SegmentConcentrationHHI | 69 | +0.021 | +0.021 | 2.4 | +0.021 | 2.6 | +0.029 | 0.53 | 3/3 | 3 | Kandidaat |
| CurrentSignal.InvestorCrowd.InvestorScore | 8 | +0.017 | +0.019 | 0.6 | +0.020 | 0.6 | +0.015 | 0.80 | 1/1 | 0 | Ruis |
| SignalMomentum.ScoreMomentum.ZacksRankWeeklyDelta | 6 | +0.015 | +0.019 | 0.9 | +0.018 | 1.0 | +0.016 | 0.88 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.TopSegmentDependency | 69 | +0.018 | +0.018 | 1.8 | +0.017 | 1.8 | +0.025 | 0.53 | 3/3 | 2 | Ruis |
| CurrentSignal.CompositeScores.SmartScore | 8 | +0.012 | +0.017 | 0.6 | +0.009 | 0.4 | +0.025 | 0.99 | 1/1 | 1 | Ruis |
| CurrentSignal.InvestorCrowd.InvestorChange7D | 8 | +0.016 | +0.016 | 0.7 | +0.015 | 0.7 | +0.013 | 0.80 | 1/1 | 1 | Ruis |
| RelativePositioning.MarketPosition.CoverageBreadth | 7 | +0.022 | +0.016 | 1.1 | +0.021 | 1.4 | -0.024 | 1.00 | 1/1 | 0 | VolatilityProxy |
| RelativePositioning.MomentumRanking.RsRating | 69 | +0.014 | +0.014 | 0.5 | +0.011 | 0.5 | +0.011 | 1.00 | 2/3 | 0 | Ruis |
| SignalMomentum.PriceMomentum.RsRating | 69 | +0.014 | +0.014 | 0.5 | +0.011 | 0.5 | +0.011 | 1.00 | 2/3 | 0 | Ruis |
| Foundation.ShareholderReturns.DividendGrowth | 69 | +0.013 | +0.014 | 1.8 | +0.010 | 1.5 | +0.004 | 0.63 | 3/3 | 1 | Ruis |
| CurrentSignal.NewsSentiment.MediaBearishAbsence | 23 | +0.017 | +0.014 | 0.7 | +0.013 | 0.8 | +0.026 | 0.67 | 1/1 | 1 | Ruis |
| SignalMomentum.ConsensusMomentum.AllBuyTrend | 46 | +0.015 | +0.014 | 1.1 | +0.014 | 1.3 | +0.017 | 1.00 | 1/2 | 1 | Ruis |
| RelativePositioning.MomentumRanking.Momentum12M | 7 | +0.023 | +0.013 | 0.1 | +0.013 | 0.2 | +0.025 | 1.00 | 1/1 | 0 | Ruis |
| RelativePositioning.MarketPosition.CoverageBreadthDelta | 7 | +0.010 | +0.011 | 1.2 | +0.012 | 0.9 | +0.004 | 1.00 | 1/1 | 0 | Ruis |
| Foundation.RevenueStability.RevenueCagr5Y | 69 | +0.007 | +0.011 | 0.4 | +0.009 | 0.3 | -0.007 | 0.05 | 3/3 | 0 | Ruis |
| Foundation.Profitability.GrossMarginTrend | 56 | +0.008 | +0.011 | 0.3 | -+0.000 | -0.0 | +0.007 | 0.04 | 2/3 | 0 | Ruis |
| SignalMomentum.ConsensusMomentum.AllBuyCountWeeklyDelta | 6 | +0.011 | +0.010 | 0.4 | +0.008 | 0.3 | +0.012 | 0.88 | 1/1 | 0 | Ruis |
| SignalMomentum.ConsensusMomentum.SellDeclineTrend | 46 | +0.012 | +0.010 | 1.0 | +0.011 | 1.3 | +0.012 | 1.00 | 2/2 | 1 | Ruis |
| Foundation.Profitability.NetMarginSlope8Q | 69 | +0.008 | +0.010 | 0.8 | +0.011 | 0.9 | +0.009 | 0.44 | 3/3 | 0 | Ruis |

## Level × Delta grids (strong leaves)

### CurrentSignal.AnalystConsensus.AllBuyDominance — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.01 | -0.10 | +0.04 |
| Mid | +0.02 | -0.03 | -0.08 |
| High | +0.15 | +0.13 | -0.05 |

### CurrentSignal.CompositeScores.SmartScore — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.01 | -0.17 | +0.08 |
| Mid | -0.03 | +0.02 | +0.04 |
| High | -0.09 | +0.17 | -0.02 |

### CurrentSignal.CompositeScores.ZacksRank — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.04 | -0.19 | -0.13 |
| Mid | +0.03 | +0.00 | +0.04 |
| High | -0.02 | +0.15 | -+0.00 |

### CurrentSignal.EarningsPower.RevenueSurpriseMagnitude4Q — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.02 | -0.08 | -0.02 |
| Mid | +0.10 | +0.01 | +0.10 |
| High | +0.05 | +0.06 | +0.04 |

### CurrentSignal.InvestorCrowd.InvestorHolding — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.02 | -0.26 | +0.02 |
| Mid | +0.01 | -0.02 | +0.02 |
| High | -0.09 | +0.29 | -0.05 |

### CurrentSignal.NewsSentiment.NewsSentimentScore — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.01 | -0.05 | +0.04 |
| Mid | +0.05 | -0.06 | -0.06 |
| High | -0.03 | +0.14 | +0.01 |

### CurrentSignal.TechnicalPosition.FiftyTwoWeekRangePosition — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.19 | -0.40 | +0.10 |
| Mid | +0.04 | +0.04 | -0.01 |
| High | -0.14 | +0.36 | -0.15 |

### CurrentSignal.TechnicalPosition.PriceVsSma200 — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.18 | -0.37 | +0.14 |
| Mid | +0.05 | -0.08 | -0.02 |
| High | -0.11 | +0.43 | -0.15 |

### Foundation.BalanceSheet.CurrentRatio — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.11 |  |
| Mid |  | +0.00 |  |
| High |  | +0.11 |  |

### Foundation.BalanceSheet.DebtToAssets — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.10 |  |
| Mid |  | +0.05 |  |
| High |  | +0.06 |  |

### Foundation.Profitability.ReturnOnEquity — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.04 |  |
| Mid |  | -0.03 |  |
| High |  | +0.08 |  |

### Foundation.RevenueStability.RevenuePerShareGrowth4Q — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.13 |  |
| Mid |  | -0.07 |  |
| High |  | +0.20 |  |

### Foundation.ShareholderReturns.TangibleBookPerShare — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.14 |  |
| Mid |  | +0.07 |  |
| High |  | +0.07 |  |

### RelativePositioning.MomentumRanking.Momentum12M — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.11 | -0.42 | +0.21 |
| Mid | -0.09 | -0.08 | +0.02 |
| High | -0.08 | +0.51 | -0.04 |

### RelativePositioning.MomentumRanking.Perf6MRanking — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.21 | -0.33 | +0.09 |
| Mid | +0.06 | -0.09 | -0.09 |
| High | -0.02 | +0.42 | -0.15 |

### SignalMomentum.PriceMomentum.PerfHalfYear — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.21 | -0.33 | +0.09 |
| Mid | +0.06 | -0.09 | -0.09 |
| High | -0.02 | +0.42 | -0.15 |

### SignalMomentum.PriceMomentum.PerfYear — Peak10to15w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.20 | -0.46 | +0.07 |
| Mid | +0.05 | -0.06 | -0.09 |
| High | -0.02 | +0.52 | -0.13 |

### CurrentSignal.AnalystConsensus.AllAnalystConsensus — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.04 | -0.02 | +0.00 |
| Mid | -0.12 | -0.02 | +0.05 |
| High | -0.03 | +0.06 | +0.07 |

### CurrentSignal.AnalystConsensus.AllBuyDominance — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.02 | -0.05 | -0.03 |
| Mid | -0.01 | -0.02 | -0.13 |
| High | +0.03 | +0.07 | -0.04 |

### CurrentSignal.CompositeScores.SmartScore — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.05 | -0.09 | +0.04 |
| Mid | -0.02 | +0.01 | +0.03 |
| High | -+0.00 | +0.09 | +0.01 |

### CurrentSignal.CompositeScores.ZacksRank — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.10 | -0.10 | -0.09 |
| Mid | -0.05 | +0.00 | +0.08 |
| High | -0.18 | +0.08 | +0.04 |

### CurrentSignal.InvestorCrowd.InvestorHolding — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.06 | -0.14 | -+0.00 |
| Mid | -0.04 | -+0.00 | +0.04 |
| High | -0.08 | +0.14 | +0.17 |

### CurrentSignal.NewsSentiment.NewsSentimentScore — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.05 | -0.04 | +0.13 |
| Mid | -0.01 | -0.03 | +0.02 |
| High | -0.06 | +0.08 | +0.01 |

### CurrentSignal.TechnicalPosition.FiftyTwoWeekRangePosition — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.00 | -0.20 | -0.07 |
| Mid | +0.01 | +0.03 | +0.04 |
| High | -0.03 | +0.17 | +0.01 |

### CurrentSignal.TechnicalPosition.PriceVsSma200 — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.03 | -0.19 | -0.05 |
| Mid | +0.07 | -0.03 | +0.04 |
| High | -0.08 | +0.22 | -0.10 |

### Foundation.RevenueStability.RevenuePerShareGrowth4Q — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.06 |  |
| Mid |  | -0.04 |  |
| High |  | +0.10 |  |

### Foundation.RevenueStability.SegmentConcentrationHHI — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.03 | +0.00 | +0.03 |
| Mid | -0.09 | -+0.00 | +0.07 |
| High | -0.04 | -+0.00 | +0.07 |

### Foundation.RevenueStability.TopSegmentDependency — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.03 | +0.01 | +0.02 |
| Mid | -0.08 | -+0.00 | +0.05 |
| High | -0.01 | -0.01 | +0.06 |

### Foundation.ShareholderReturns.TangibleBookPerShare — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.07 |  |
| Mid |  | +0.03 |  |
| High |  | +0.04 |  |

### RelativePositioning.MarketPosition.RangePosition52W — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.02 | -0.14 | -0.09 |
| Mid | +0.03 | +0.01 | +0.02 |
| High | +0.02 | +0.12 | -0.05 |

### RelativePositioning.MomentumRanking.Momentum12M — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.05 | -0.22 | +0.09 |
| Mid | -0.11 | -0.03 | -0.03 |
| High | +0.02 | +0.26 | +0.13 |

### RelativePositioning.MomentumRanking.Perf6MRanking — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.05 | -0.16 | -0.05 |
| Mid | +0.04 | -0.04 | +0.02 |
| High | -0.09 | +0.21 | -0.07 |

### RelativePositioning.MomentumRanking.PerfRanking — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.10 | -0.12 | -0.05 |
| Mid | -0.01 | -0.05 | -0.06 |
| High | -0.07 | +0.17 | -0.08 |

### SignalMomentum.ConsensusMomentum.AllBuyTrend — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.06 | -0.03 | -0.01 |
| Mid | -0.02 | +0.03 | +0.01 |
| High | +0.00 | -0.02 | +0.02 |

### SignalMomentum.PriceMomentum.PerfHalfYear — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.05 | -0.16 | -0.05 |
| Mid | +0.04 | -0.04 | +0.02 |
| High | -0.09 | +0.21 | -0.07 |

### SignalMomentum.PriceMomentum.PerfQuarter — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.10 | -0.12 | -0.05 |
| Mid | -0.01 | -0.05 | -0.06 |
| High | -0.07 | +0.17 | -0.08 |

### SignalMomentum.PriceMomentum.PerfYear — Peak3to5w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.04 | -0.24 | -0.02 |
| Mid | +0.07 | -0.03 | +0.03 |
| High | -0.03 | +0.27 | -0.06 |

### CurrentSignal.AnalystConsensus.AllAnalystConsensus — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.03 | -0.02 | -0.01 |
| Mid | -0.12 | -0.02 | +0.04 |
| High | -0.01 | +0.08 | +0.02 |

### CurrentSignal.AnalystConsensus.AllBuyDominance — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.04 | -0.07 | -+0.00 |
| Mid | +0.01 | -0.03 | -0.12 |
| High | +0.18 | +0.10 | -0.07 |

### CurrentSignal.AnalystConsensus.AllSellAbsence — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.02 | -0.04 | -0.03 |
| Mid |  | +0.01 | -0.03 |
| High |  |  |  |

### CurrentSignal.CompositeScores.SmartScore — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.02 | -0.13 | +0.05 |
| Mid | -0.03 | +0.01 | +0.04 |
| High | -0.04 | +0.13 | -+0.00 |

### CurrentSignal.CompositeScores.ZacksRank — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.08 | -0.15 | -0.01 |
| Mid | +0.04 | +0.00 | +0.14 |
| High | -0.21 | +0.12 | +0.01 |

### CurrentSignal.EarningsPower.RevenueSurpriseMagnitude4Q — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.02 | -0.06 | -0.01 |
| Mid | +0.06 | +0.01 | +0.02 |
| High | +0.10 | +0.03 | +0.07 |

### CurrentSignal.InvestorCrowd.InvestorChange30D — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -+0.00 | -0.06 | +0.07 |
| Mid | -0.09 | -0.02 | +0.04 |
| High | -0.20 | +0.09 | +0.05 |

### CurrentSignal.InvestorCrowd.InvestorChange7D — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.04 | -0.06 | -0.01 |
| Mid | -0.01 | +0.03 | +0.15 |
| High | -0.21 | +0.06 | +0.03 |

### CurrentSignal.InvestorCrowd.InvestorHolding — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.01 | -0.20 | +0.02 |
| Mid | -0.05 | -0.01 | +0.05 |
| High | -0.15 | +0.21 | +0.14 |

### CurrentSignal.InvestorCrowd.InvestorScore — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.01 | -0.07 | -0.02 |
| Mid | -0.07 | -0.02 | +0.06 |
| High | -0.07 | +0.08 | +0.06 |

### CurrentSignal.NewsSentiment.NewsSentimentScore — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.04 | -0.05 | +0.09 |
| Mid | +0.02 | -0.04 | -0.02 |
| High | -0.03 | +0.11 | +0.01 |

### CurrentSignal.TechnicalPosition.FiftyTwoWeekRangePosition — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.22 | -0.31 | +0.04 |
| Mid | -0.02 | +0.04 | +0.02 |
| High | -0.15 | +0.27 | -0.12 |

### CurrentSignal.TechnicalPosition.PriceVsSma200 — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.21 | -0.29 | +0.14 |
| Mid | +0.03 | -0.04 | +0.01 |
| High | -0.20 | +0.33 | -0.17 |

### Foundation.BalanceSheet.DebtToAssets — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.08 |  |
| Mid |  | +0.03 |  |
| High |  | +0.05 |  |

### Foundation.Profitability.ReturnOnEquity — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.04 |  |
| Mid |  | -0.02 |  |
| High |  | +0.06 |  |

### Foundation.RevenueStability.RevenuePerShareGrowth4Q — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.10 |  |
| Mid |  | -0.05 |  |
| High |  | +0.15 |  |

### Foundation.RevenueStability.SegmentConcentrationHHI — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.04 | +0.00 | +0.06 |
| Mid | -0.11 | -+0.00 | +0.07 |
| High | -0.06 | +0.01 | +0.03 |

### Foundation.RevenueStability.TopSegmentDependency — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.03 | +0.00 | +0.05 |
| Mid | -0.08 | -0.01 | +0.04 |
| High | -0.04 | +0.02 | +0.02 |

### Foundation.ShareholderReturns.NetIncomePerShare — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.06 |  |
| Mid |  | -+0.00 |  |
| High |  | +0.06 |  |

### Foundation.ShareholderReturns.TangibleBookPerShare — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low |  | -0.11 |  |
| Mid |  | +0.05 |  |
| High |  | +0.06 |  |

### RelativePositioning.MarketPosition.CoverageBreadth — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.02 | -0.07 | -0.12 |
| Mid | +0.04 | +0.00 | -+0.00 |
| High | +0.14 | -0.02 | +0.02 |

### RelativePositioning.MarketPosition.RangePosition52W — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.16 | -0.23 | +0.16 |
| Mid | -0.04 | +0.01 | -+0.00 |
| High | -0.11 | +0.20 | -0.14 |

### RelativePositioning.MomentumRanking.Momentum12M — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.07 | -0.33 | +0.19 |
| Mid | -0.08 | -0.05 | +0.00 |
| High | -0.07 | +0.38 | +0.09 |

### RelativePositioning.MomentumRanking.Perf6MRanking — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.22 | -0.25 | +0.07 |
| Mid | +0.10 | -0.05 | -0.09 |
| High | -0.12 | +0.31 | -0.19 |

### RelativePositioning.MomentumRanking.PerfRanking — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.15 | -0.20 | +0.03 |
| Mid | +0.13 | -0.06 | -+0.00 |
| High | -0.15 | +0.26 | -0.14 |

### SignalMomentum.ConsensusMomentum.AllBuyTrend — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.05 | -0.01 | -0.04 |
| Mid | -0.03 | +0.05 | +0.00 |
| High | +0.01 | -0.01 | +0.01 |

### SignalMomentum.PriceMomentum.PerfHalfYear — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.22 | -0.25 | +0.07 |
| Mid | +0.10 | -0.05 | -0.09 |
| High | -0.12 | +0.31 | -0.19 |

### SignalMomentum.PriceMomentum.PerfQuarter — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.15 | -0.20 | +0.03 |
| Mid | +0.13 | -0.06 | -+0.00 |
| High | -0.15 | +0.26 | -0.14 |

### SignalMomentum.PriceMomentum.PerfYear — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | +0.21 | -0.35 | +0.05 |
| Mid | +0.04 | -0.03 | -0.01 |
| High | -0.06 | +0.39 | -0.17 |

### SignalMomentum.ScoreMomentum.AiScoreDelta — Peak7to9w

| Level \ Delta | Low | Mid | High |
|---|---|---|---|
| Low | -0.09 | -0.06 | +0.03 |
| Mid | -0.01 | +0.01 | -0.04 |
| High | +0.16 | +0.08 | +0.06 |

