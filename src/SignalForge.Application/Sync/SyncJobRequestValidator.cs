namespace SignalForge.Application.Sync;

public static class SyncJobRequestValidator
{
    public const int MaximumRangeDays = 5000;
    public static readonly DateOnly EarliestDate = new(2000, 1, 1);

    public static IReadOnlyDictionary<string, string[]> Validate(SubmitSyncJobRequest request, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();

        if (!SyncSources.IsKnown(request.Source))
        {
            errors[nameof(request.Source)] = ["The source is not supported."];
        }

        var earliestDate = request.Source == SyncSources.FinraDailyShortSaleVolume
            ? SyncSources.FinraDailyShortSaleVolumeEarliestDate
            : EarliestDate;
        if (request.FromDate < earliestDate)
        {
            errors[nameof(request.FromDate)] = [$"The start date cannot be before {earliestDate:yyyy-MM-dd} for this source."];
        }

        if (request.ToDate > today)
        {
            errors[nameof(request.ToDate)] = ["The end date cannot be in the future."];
        }

        if (request.FromDate > request.ToDate)
        {
            errors[nameof(request.FromDate)] = ["The start date must not be after the end date."];
        }
        else if (request.ToDate.DayNumber - request.FromDate.DayNumber + 1 > MaximumRangeDays)
        {
            errors[nameof(request.ToDate)] = [$"The range cannot exceed {MaximumRangeDays} days."];
        }

        return errors;
    }
}
