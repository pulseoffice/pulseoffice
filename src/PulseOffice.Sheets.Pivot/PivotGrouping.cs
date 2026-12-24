using System.Globalization;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public interface IPivotGrouping
{
    string KeyOf(CellValue value, PivotField field);

    double? OrderOf(string key, PivotField field);

    int CatchAllOf(string key, PivotField field);
}

public sealed class PivotGrouping(Func<double, DateTime>? serialToDate = null) : IPivotGrouping
{
    private readonly Func<double, DateTime> _serialToDate = serialToDate
        ?? (serial => new DateOnly(1899, 12, 30).ToDateTime(TimeOnly.MinValue).AddDays(serial));

    public string KeyOf(CellValue value, PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var key = UngroupedKeyOf(value, field);
        if (field.ManualGroups.Count == 0) return key;
        foreach (var group in field.ManualGroups)
            if (group.Items.Contains(key, StringComparer.Ordinal)) return PivotValues.TextKeyOf(group.Name);
        return key;
    }

    private string UngroupedKeyOf(CellValue value, PivotField field)
    {

        if (field.DateGrouping != DateGrouping.None && value.TryCoerceToNumber(out var serial) && serial is > MinimumSerial and < MaximumSerial)
            return field.GroupBounds?.Start is { } first && serial < first ? Below + DateKey(_serialToDate(first), DateGrouping.Days)
                : field.GroupBounds?.End is { } last && serial > last ? Above + DateKey(_serialToDate(last), DateGrouping.Days)
                : field.DatePartOnly
                ? DatePartKey(_serialToDate(serial), field.DateGrouping)
                : DateKey(_serialToDate(serial), field.DateGrouping);

        if (field.NumericGroupInterval is { } interval && interval > 0
            && value.TryCoerceToNumber(out var number))
        {
            var origin = field.GroupBounds?.Start;
            if (origin is { } low && number < low) return Below + _bins.Format(low);
            if (field.GroupBounds?.End is { } high && number > high) return Above + _bins.Format(high);
            var start = origin is { } from ? from + _bins.StartOf(number - from, interval) : _bins.StartOf(number, interval);
            return string.Create(CultureInfo.InvariantCulture,
                $"{_bins.Format(start)}{BinSeparator}{_bins.Format(start + interval)}");
        }

        return PivotValues.KeyOf(value);
    }

    public double? OrderOf(string key, PivotField field)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(field);

        if (field.NumericGroupInterval is not { } interval || interval <= 0) return null;

        var separator = key.IndexOf(BinSeparator, 1, StringComparison.Ordinal);
        return separator > 0
            && double.TryParse(key[..separator], NumberStyles.Float, CultureInfo.InvariantCulture, out var start)
                ? start
                : null;
    }

    public int CatchAllOf(string key, PivotField field)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(field);
        if (field.GroupBounds is null || key.Length < 2) return 0;
        if (field.NumericGroupInterval is null && field.DateGrouping == DateGrouping.None) return 0;
        return key.StartsWith(Below, StringComparison.Ordinal) ? -1 : key.StartsWith(Above, StringComparison.Ordinal) ? 1 : 0;
    }

    public const string Below = "<";

    public const string Above = ">";

    private const string BinSeparator = "-";
    private const double MinimumSerial = -657435;
    private const double MaximumSerial = 2958466;

    private readonly NumericBins _bins = new();

    private static string DatePartKey(DateTime moment, DateGrouping grouping) => grouping switch
    {
        DateGrouping.Years => moment.ToString("yyyy", CultureInfo.InvariantCulture),
        DateGrouping.Quarters => string.Create(CultureInfo.InvariantCulture, $"T{(moment.Month - 1) / 3 + 1}"),
        DateGrouping.Months => moment.ToString("MM", CultureInfo.InvariantCulture),
        DateGrouping.Days => moment.ToString("MM-dd", CultureInfo.InvariantCulture),
        DateGrouping.Hours => moment.ToString("HH", CultureInfo.InvariantCulture),
        DateGrouping.Minutes => moment.ToString("mm", CultureInfo.InvariantCulture),
        DateGrouping.Seconds => moment.ToString("ss", CultureInfo.InvariantCulture),
        _ => moment.ToString("O", CultureInfo.InvariantCulture),
    };

    private static string DateKey(DateTime moment, DateGrouping grouping) => grouping switch
    {
        DateGrouping.Years => moment.ToString("yyyy", CultureInfo.InvariantCulture),
        DateGrouping.Quarters => string.Create(CultureInfo.InvariantCulture,
            $"{moment:yyyy}-T{(moment.Month - 1) / 3 + 1}"),
        DateGrouping.Months => moment.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        DateGrouping.Days => moment.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateGrouping.Hours => moment.ToString("yyyy-MM-dd HH", CultureInfo.InvariantCulture),
        DateGrouping.Minutes => moment.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateGrouping.Seconds => moment.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        _ => moment.ToString("O", CultureInfo.InvariantCulture),
    };
}

internal sealed class NumericBins
{
    private const double RelativeTolerance = 1e-9;

    public double StartOf(double number, double interval)
    {
        var ratio = number / interval;
        var nearest = Math.Round(ratio);
        var index = Math.Abs(ratio - nearest) <= RelativeTolerance * Math.Max(1, Math.Abs(ratio))
            ? nearest
            : Math.Floor(ratio);

        return index * interval;
    }

    public string Format(double value) =>
        Math.Round(value, 12).ToString("0.############", CultureInfo.InvariantCulture);
}
