using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraShortQueryService(
    IEntityQuery<FinraShortInterest> ShortInterestQuery,
    IEntityQuery<FinraShortVolumeDaily> ShortDailyVolumeQuery)
    : IFinraShortQuery
{
    public async Task<FinraShortFreshness> GetFreshness(
        int stockId,
        DateOnly siThreshold,
        CancellationToken cancellationToken)
    {
        var shortInterestTask = ShortInterestQuery.Count(
            s => s.StockId == stockId && s.SyncDate >= siThreshold,
            cancellationToken);

        var dailyCommand = new QueryCommand<FinraShortVolumeDaily>();
        dailyCommand.AddCondition(r => r.StockId == stockId);
        dailyCommand.AddOrder(true, r => r.Date);
        var shortDailyVolumeTask = ShortDailyVolumeQuery.First(dailyCommand, cancellationToken);

        await Task.WhenAll(shortInterestTask, shortDailyVolumeTask);

        return new FinraShortFreshness(
            ShortInterestIsFresh: shortInterestTask.Result > 0,
            LatestShortVolumeDailyDate: shortDailyVolumeTask.Result?.Date);
    }
}
