using System.Globalization;

namespace PulseOffice.Sheets.Pivot;

public interface IPivotItemFilters
{
    bool KeepsLabel(PivotLabelFilter filter, string key);

    bool KeepsValue(PivotValueFilter filter, double value);
}

public sealed class PivotItemFilters : IPivotItemFilters
{
    public bool KeepsLabel(PivotLabelFilter filter, string key)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(key);
        var label = PivotValues.NameOf(key);
        var comparison = StringComparison.CurrentCultureIgnoreCase;
        return filter.Kind switch
        {
            PivotLabelFilterKind.Equal => Order(label, filter.Value) == 0,
            PivotLabelFilterKind.NotEqual => Order(label, filter.Value) != 0,
            PivotLabelFilterKind.BeginsWith => label.StartsWith(filter.Value, comparison),
            PivotLabelFilterKind.NotBeginsWith => !label.StartsWith(filter.Value, comparison),
            PivotLabelFilterKind.EndsWith => label.EndsWith(filter.Value, comparison),
            PivotLabelFilterKind.NotEndsWith => !label.EndsWith(filter.Value, comparison),
            PivotLabelFilterKind.Contains => label.Contains(filter.Value, comparison),
            PivotLabelFilterKind.NotContains => !label.Contains(filter.Value, comparison),
            PivotLabelFilterKind.GreaterThan => Order(label, filter.Value) > 0,
            PivotLabelFilterKind.GreaterThanOrEqual => Order(label, filter.Value) >= 0,
            PivotLabelFilterKind.LessThan => Order(label, filter.Value) < 0,
            PivotLabelFilterKind.LessThanOrEqual => Order(label, filter.Value) <= 0,
            PivotLabelFilterKind.Between => Within(label, filter),
            PivotLabelFilterKind.NotBetween => !Within(label, filter),
            _ => true,
        };
    }

    public bool KeepsValue(PivotValueFilter filter, double value)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var low = Math.Min(filter.Value, filter.Second ?? filter.Value);
        var high = Math.Max(filter.Value, filter.Second ?? filter.Value);
        return filter.Kind switch
        {
            PivotValueFilterKind.Equal => value == filter.Value,
            PivotValueFilterKind.NotEqual => value != filter.Value,
            PivotValueFilterKind.GreaterThan => value > filter.Value,
            PivotValueFilterKind.GreaterThanOrEqual => value >= filter.Value,
            PivotValueFilterKind.LessThan => value < filter.Value,
            PivotValueFilterKind.LessThanOrEqual => value <= filter.Value,
            PivotValueFilterKind.Between => value >= low && value <= high,
            PivotValueFilterKind.NotBetween => value < low || value > high,
            _ => true,
        };
    }

    private bool Within(string label, PivotLabelFilter filter)
    {
        var second = filter.Second ?? filter.Value;
        var low = Order(filter.Value, second) <= 0 ? filter.Value : second;
        var high = ReferenceEquals(low, filter.Value) ? second : filter.Value;
        return Order(label, low) >= 0 && Order(label, high) <= 0;
    }

    private int Order(string left, string right) =>
        double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
        && double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
            ? a.CompareTo(b)
            : string.Compare(left, right, StringComparison.CurrentCultureIgnoreCase);
}
