namespace PulseOffice.Sheets.UI;

public interface IPivotUpdateCost
{
    TimeSpan Limit { get; }

    TimeSpan Estimate(int rows, int columns);

    bool Slow(TimeSpan update) => update > Limit;

    bool StartsDeferred(int rows, int columns) => Slow(Estimate(rows, columns));
}

public sealed class CalibratedPivotUpdateCost(double secondsPerCell = CalibratedPivotUpdateCost.MeasuredSecondsPerCell, double limitSeconds = 0.3) : IPivotUpdateCost
{
    public const double MeasuredSecondsPerCell = 1e-6;

    public TimeSpan Limit => TimeSpan.FromSeconds(limitSeconds);

    public TimeSpan Estimate(int rows, int columns) =>
        TimeSpan.FromSeconds((double)Math.Max(0, rows) * Math.Max(1, columns) * secondsPerCell);
}
