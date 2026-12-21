namespace PulseOffice.Document.Slicers;

public readonly record struct TimelinePeriod(DateOnly First, DateOnly Last);

public sealed class TimelinePeriods
{
    public TimelinePeriod Of(TimelineLevel level, DateOnly date)
    {
        var first = level switch
        {
            TimelineLevel.Years => new DateOnly(date.Year, 1, 1),
            TimelineLevel.Quarters => new DateOnly(date.Year, ((date.Month - 1) / 3 * 3) + 1, 1),
            TimelineLevel.Months => new DateOnly(date.Year, date.Month, 1),
            _ => date,
        };
        return new TimelinePeriod(first, LastOf(level, first));
    }

    public int IndexOf(TimelineLevel level, DateOnly origin, DateOnly date)
    {
        var start = Of(level, origin).First;
        return level switch
        {
            TimelineLevel.Years => date.Year - start.Year,
            TimelineLevel.Quarters => ((date.Year - start.Year) * 4) + ((date.Month - 1) / 3) - ((start.Month - 1) / 3),
            TimelineLevel.Months => ((date.Year - start.Year) * 12) + date.Month - start.Month,
            _ => date.DayNumber - start.DayNumber,
        };
    }

    public TimelinePeriod At(TimelineLevel level, DateOnly origin, int index)
    {
        var start = Of(level, origin).First;
        var months = level switch
        {
            TimelineLevel.Years => index * 12,
            TimelineLevel.Quarters => index * 3,
            TimelineLevel.Months => index,
            _ => 0,
        };
        var first = level == TimelineLevel.Days
            ? DateOnly.FromDayNumber(Math.Clamp(start.DayNumber + index, DateOnly.MinValue.DayNumber, DateOnly.MaxValue.DayNumber))
            : start.AddMonths(Math.Clamp(months, -(((start.Year - 1) * 12) + start.Month - 1), ((9999 - start.Year) * 12) + 12 - start.Month));
        return Of(level, first);
    }

    public int Count(TimelineLevel level, DateOnly first, DateOnly last) => Math.Max(1, IndexOf(level, first, last) + 1);

    private DateOnly LastOf(TimelineLevel level, DateOnly first)
    {
        var months = level switch
        {
            TimelineLevel.Years => 12,
            TimelineLevel.Quarters => 3,
            TimelineLevel.Months => 1,
            _ => 0,
        };
        if (months == 0) return first;
        return first.Year == 9999 && first.Month + months > 12 ? DateOnly.MaxValue : first.AddMonths(months).AddDays(-1);
    }
}
