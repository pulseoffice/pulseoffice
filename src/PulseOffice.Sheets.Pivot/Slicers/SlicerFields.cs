using System.Globalization;
using PulseOffice.Document.Slicers;

namespace PulseOffice.Sheets.Pivot.Slicers;

public interface ISlicerFields
{
    string LevelOf(PivotField field);

    PivotField? Find(PivotDefinition pivot, SlicerTarget target);

    PivotField? Resolve(PivotDefinition pivot, IPivotSource source, SlicerTarget target);

    PivotDefinition Exclude(PivotDefinition pivot, PivotField field, IReadOnlyCollection<string> excluded);
}

public sealed class SlicerFields : ISlicerFields
{
    private const string DatePrefix = "date:";
    private const string CalendarPrefix = "calendar:";
    private const string RangePrefix = "range:";
    private const string GroupPrefix = "group:";

    public string LevelOf(PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.DateGrouping != DateGrouping.None) return (field.DatePartOnly || field.DateGrouping == DateGrouping.Years ? DatePrefix : CalendarPrefix) + field.DateGrouping;
        if (field.NumericGroupInterval is { } interval) return RangePrefix + interval.ToString("R", CultureInfo.InvariantCulture);
        return field.ManualGroups.Count > 0 ? GroupPrefix + field.Label : string.Empty;
    }

    public PivotField? Find(PivotDefinition pivot, SlicerTarget target)
    {
        ArgumentNullException.ThrowIfNull(pivot);
        ArgumentNullException.ThrowIfNull(target);
        return pivot.Fields
            .Where(field => field.Area != PivotArea.Value && !field.IsCalculated
                && string.Equals(field.SourceName, target.FieldName, StringComparison.Ordinal) && LevelOf(field) == target.Level)
            .OrderBy(field => field.Area == PivotArea.Unused)
            .FirstOrDefault();
    }

    public PivotField? Resolve(PivotDefinition pivot, IPivotSource source, SlicerTarget target)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (Find(pivot, target) is { } known) return known;
        for (var column = 0; column < source.Headers.Count; column++)
            if (string.Equals(source.Headers[column], target.FieldName, StringComparison.Ordinal))
                return Leveled(new PivotField { SourceName = target.FieldName, SourceColumnIndex = column }, target.Level);
        return null;
    }

    public PivotDefinition Exclude(PivotDefinition pivot, PivotField field, IReadOnlyCollection<string> excluded)
    {
        ArgumentNullException.ThrowIfNull(pivot);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(excluded);
        var at = pivot.Fields.ToList().IndexOf(field);
        if (at < 0) return excluded.Count == 0 ? pivot : pivot with { Fields = [.. pivot.Fields, field with { ExcludedValues = excluded }] };
        if (field.Area == PivotArea.Unused && excluded.Count == 0) return pivot with { Fields = [.. pivot.Fields.Where((_, index) => index != at)] };
        return pivot with { Fields = [.. pivot.Fields.Select((known, index) => index == at ? known with { ExcludedValues = excluded } : known)] };
    }

    private PivotField? Leveled(PivotField field, string level)
    {
        if (level.Length == 0) return field;
        if (level.StartsWith(RangePrefix, StringComparison.Ordinal) && double.TryParse(level[RangePrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var interval))
            return field with { NumericGroupInterval = interval };
        if (level.StartsWith(DatePrefix, StringComparison.Ordinal) && Enum.TryParse<DateGrouping>(level[DatePrefix.Length..], out var part))
            return field with { DateGrouping = part, DatePartOnly = true };
        if (level.StartsWith(CalendarPrefix, StringComparison.Ordinal) && Enum.TryParse<DateGrouping>(level[CalendarPrefix.Length..], out var calendar))
            return field with { DateGrouping = calendar };
        return null;
    }
}
