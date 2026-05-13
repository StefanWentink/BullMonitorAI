using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Fred;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class MacroRegimeQueryService(
    IEntityQuery<MacroIndicator> IndicatorQuery) : IMacroRegimeQueryService
{
    private static readonly string[] SeriesIds = ["T10Y2Y", "FEDFUNDS", "VIXCLS"];

    public async Task<MacroRegimeResult?> GetRegimeAsync(CancellationToken cancellationToken)
    {
        var trendCutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90));
        var map = new Dictionary<string, MacroIndicator?>(SeriesIds.Length);
        var trends = new Dictionary<string, List<MacroObservationPoint>>(SeriesIds.Length);

        foreach (var seriesId in SeriesIds)
        {
            var latestCommand = new QueryCommand<MacroIndicator>();
            latestCommand.AddCondition(m => m.SeriesId == seriesId);
            latestCommand.AddOrder(true, m => m.Date);
            map[seriesId] = await IndicatorQuery.First(latestCommand, cancellationToken);

            var trendCommand = new QueryCommand<MacroIndicator>();
            trendCommand.AddCondition(m => m.SeriesId == seriesId && m.Date >= trendCutoff);
            var raw = await IndicatorQuery.Get(trendCommand, cancellationToken);

            trends[seriesId] = raw
                .Where(m => m.Value.HasValue)
                .OrderBy(m => m.Date)
                .Select(m => new MacroObservationPoint(m.Date, m.Value!.Value))
                .ToList();
        }

        if (map.Values.All(v => v is null))
            return null;

        return BuildRegime(map, trends);
    }

    private static MacroRegimeResult BuildRegime(
        Dictionary<string, MacroIndicator?> map,
        Dictionary<string, List<MacroObservationPoint>> trends)
    {
        var yieldCurve = map.GetValueOrDefault("T10Y2Y");
        var fedFunds = map.GetValueOrDefault("FEDFUNDS");
        var vix = map.GetValueOrDefault("VIXCLS");

        int bearish = 0;
        if (yieldCurve?.Value < 0) bearish++;
        if (fedFunds?.Value > 5.0) bearish++;
        if (vix?.Value > 30.0) bearish++;

        var yieldCurveTrend = trends.GetValueOrDefault("T10Y2Y") ?? [];
        var fedFundsTrend = trends.GetValueOrDefault("FEDFUNDS") ?? [];
        var vixTrend = trends.GetValueOrDefault("VIXCLS") ?? [];

        var yieldCurveDelta = MacroRegimeResult.TrendDelta(yieldCurveTrend);
        var fedFundsDelta = MacroRegimeResult.TrendDelta(fedFundsTrend);
        var vixDelta = MacroRegimeResult.TrendDelta(vixTrend);

        return new MacroRegimeResult
        {
            RegimeLabel = bearish >= 2 ? "Red" : bearish == 1 ? "Amber" : "Green",
            BearishSignalCount = bearish,
            YieldCurveSpread = yieldCurve?.Value,
            YieldCurveDate = yieldCurve?.Date,
            YieldCurveTrend = yieldCurveTrend,
            YieldCurveDelta = yieldCurveDelta,
            YieldCurveSignal = MacroRegimeResult.DeltaSignal(yieldCurveDelta, goodIfUp: true),
            FedFundsRate = fedFunds?.Value,
            FedFundsDate = fedFunds?.Date,
            FedFundsTrend = fedFundsTrend,
            FedFundsDelta = fedFundsDelta,
            FedFundsSignal = MacroRegimeResult.DeltaSignal(fedFundsDelta, goodIfUp: false),
            VixClose = vix?.Value,
            VixDate = vix?.Date,
            VixTrend = vixTrend,
            VixDelta = vixDelta,
            VixSignal = MacroRegimeResult.DeltaSignal(vixDelta, goodIfUp: false),
        };
    }
}
