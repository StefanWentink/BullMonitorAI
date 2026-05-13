using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class ExchangeRateQueryService(
    IEntityQuery<ExchangeRateHistory> RateQuery) : IExchangeRateQueryService
{
    public async Task<ExchangeRateHistory?> GetLatestAsync(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<ExchangeRateHistory>();
        command.AddOrder(true, r => r.Date);
        return await RateQuery.First(command, cancellationToken);
    }

    public async Task<ExchangeRateHistory?> GetTodayAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var command = new QueryCommand<ExchangeRateHistory>();
        command.AddCondition(r => r.Date == today);
        return await RateQuery.Single(command, cancellationToken);
    }

    public async Task<(ExchangeRateHistory? Week1, ExchangeRateHistory? Month1)> GetHistoricalAnchorsAsync(
        CancellationToken cancellationToken)
    {
        var target7d = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7));
        var target30d = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));

        var week1Command = new QueryCommand<ExchangeRateHistory>();
        week1Command.AddCondition(r => r.Date <= target7d);
        week1Command.AddOrder(true, r => r.Date);

        var month1Command = new QueryCommand<ExchangeRateHistory>();
        month1Command.AddCondition(r => r.Date <= target30d);
        month1Command.AddOrder(true, r => r.Date);

        var week1 = await RateQuery.First(week1Command, cancellationToken);
        var month1 = await RateQuery.First(month1Command, cancellationToken);

        return (week1, month1);
    }
}
