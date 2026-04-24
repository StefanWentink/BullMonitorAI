using BullMonitor.Data.Abstractions.Models;
using BullMonitor.ML.Data;

namespace BullMonitor.ML.Contributors;

/// <summary>
/// Converts a <see cref="StockAnalysisData"/> snapshot (already in memory during
/// scoring) into a minimal <see cref="MlRawTrainingRow"/> suitable for inference.
/// No database round-trip is performed — this is intentionally a pure projection.
///
/// Note: TipRanksRating and ZacksRating are not used here (insufficient history).
/// Drug-pipeline stocks are flagged via <see cref="MlRawTrainingRow.HasDrugPipeline"/>
/// so the contributor can skip scoring for them (separate model).
/// </summary>
internal static class InferenceRowAdapter
{
    public static MlRawTrainingRow? FromAnalysisData(StockAnalysisData data)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Analyst events from StockAnalysisData.AnalystRatings
        var analystEvents = data.AnalystRatings
            .Select(r => new AnalystEvent(
                r.RatingDate,
                r.NewRating,
                r.Action,
                r.PriceTarget,
                r.PreviousPriceTarget,
                r.AnalystRank,
                r.AnalystSuccessRate))
            .ToList();

        // Consensus snapshots — all-analyst and top-analyst windows
        var consensusAll  = data.ConsensusHistory.LastOrDefault(c => !c.IsTopAnalysts);
        var consensusTop  = data.ConsensusHistory.LastOrDefault(c => c.IsTopAnalysts);
        var consMinus14   = data.ConsensusHistory
            .Where(c => !c.IsTopAnalysts && c.Date <= today.AddDays(-14))
            .MaxBy(c => c.Date);

        // Insider events
        var insiderEvents = data.InsiderTransactions
            .Select(t => new InsiderEvent(
                t.TransactionDate,
                t.TransactionType,
                t.ActionType,
                t.SharesAmount,
                t.InsiderRole))
            .ToList();

        // Earnings context
        var sortedEarnings = data.EarningsHistory
            .Where(e => e.ReportedDate.HasValue)
            .OrderByDescending(e => e.ReportedDate!.Value)
            .ToList();

        var lastEarnings  = sortedEarnings.FirstOrDefault();
        var epsBeatStreak = sortedEarnings.TakeWhile(e => e.EpsSurprisePercent > 0).Count();
        var revBeatStreak = sortedEarnings.TakeWhile(e => e.RevenueSurprisePercent > 0).Count();

        var earnings = new EarningsContext
        {
            LastEpsSurprisePct  = lastEarnings?.EpsSurprisePercent,
            LastRevSurprisePct  = lastEarnings?.RevenueSurprisePercent,
            EpsBeatStreak       = epsBeatStreak,
            RevBeatStreak       = revBeatStreak,
            LastReportedDate    = lastEarnings?.ReportedDate,
            NextExpectedDate    = lastEarnings?.ReportedDate?.AddDays(91),
            AvgEpsSurprisePct3Q = sortedEarnings.Count > 0
                ? sortedEarnings.Take(3).Average(e => e.EpsSurprisePercent ?? 0)
                : null,
            EarningsBothBeat    = lastEarnings?.EpsSurprisePercent > 0 && lastEarnings?.RevenueSurprisePercent > 0,
        };

        // Options flow
        var optionsNow    = data.OptionsFlow.Count > 0 ? data.OptionsFlow[0] : null;
        var optionsMinus5 = data.OptionsFlow.Count > 5 ? data.OptionsFlow[5] : null;
        var optionsHistory = data.OptionsFlow
            .Select(o => new OptionsSnapshot(o.Date, o.PutCallRatio, o.CallVolume, o.PutVolume, o.ImpliedVolatility))
            .ToList();

        // Hedge fund trend — full list for streak computation

        return new MlRawTrainingRow
        {
            StockId         = data.Stock.Id,
            Symbol          = data.Stock.Symbol,
            SnapshotDate    = today,
            AnalystEvents   = analystEvents,
            ConsensusNow    = consensusAll is null ? null
                : new ConsensusWindow(consensusAll.BuyCount, consensusAll.HoldCount, consensusAll.SellCount, false),
            ConsensusMinus14D = consMinus14 is null ? null
                : new ConsensusWindow(consMinus14.BuyCount, consMinus14.HoldCount, consMinus14.SellCount, false),
            ConsensusTopNow = consensusTop is null ? null
                : new ConsensusWindow(consensusTop.BuyCount, consensusTop.HoldCount, consensusTop.SellCount, true),
            InsiderEvents   = insiderEvents,
            Earnings        = earnings,
            Options         = optionsNow is null ? null
                : new OptionsSnapshot(optionsNow.Date, optionsNow.PutCallRatio, optionsNow.CallVolume, optionsNow.PutVolume, optionsNow.ImpliedVolatility),
            OptionsMinus5D  = optionsMinus5 is null ? null
                : new OptionsSnapshot(optionsMinus5.Date, optionsMinus5.PutCallRatio, optionsMinus5.CallVolume, optionsMinus5.PutVolume, optionsMinus5.ImpliedVolatility),
            OptionsLast20D  = optionsHistory,
            HedgeFundHistory = data.HedgeFundTrend
                .Select(h => new HedgeFundSnapshot(h.TotalHolders, h.HoldersChange, h.TotalShares, h.SharesChange))
                .ToList(),
            ShortInterestHistory = [], // not loaded in the analysis path; SI signals will be MlMissing at inference
            Prices30D       = [], // not in analysis path — price momentum features will be MlMissing
            RsRating        = data.RsRating,
            HasDrugPipeline = false, // not loaded in analysis path; excluded stocks are filtered during training
        };
    }
}

