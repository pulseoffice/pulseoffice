using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxPivotGroupWriter
{
    private const double MinimumSerial = 1;
    private const double MaximumSerial = 2958466;

    private readonly IReadOnlyDictionary<DateGrouping, GroupByValues> _dateParts = new Dictionary<DateGrouping, GroupByValues>
    {
        [DateGrouping.Seconds] = GroupByValues.Seconds,
        [DateGrouping.Minutes] = GroupByValues.Minutes,
        [DateGrouping.Hours] = GroupByValues.Hours,
        [DateGrouping.Days] = GroupByValues.Days,
        [DateGrouping.Months] = GroupByValues.Months,
        [DateGrouping.Quarters] = GroupByValues.Quarters,
        [DateGrouping.Years] = GroupByValues.Years,
    };

    public bool CanWrite(PivotField field, IEnumerable<CellValue> values)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(values);
        if (field.ManualGroups.Count > 0) return field.DateGrouping == DateGrouping.None && field.NumericGroupInterval is null;
        if (!field.IsGrouped) return true;
        if (field.Area == PivotArea.Filter && Levels(field).Count > 1) return false;
        var present = values.Where(value => !value.IsEmpty).ToList();
        if (present.Count == 0 || present.Any(value => value.Kind != ValueKind.Number)) return false;
        if (field.DateGrouping != DateGrouping.None)
            return present.All(value => value.AsNumber() is >= MinimumSerial and < MaximumSerial);
        return field.NumericGroupInterval is > 0;
    }

    public XlsxPivotGroups Plan(IReadOnlyList<PivotField> fields, int columnCount, Func<PivotField, int> indexOf, Func<int, IReadOnlyList<CellValue>> valuesOf, PulseOffice.Sheets.CalculationSettings calendar)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(indexOf);
        ArgumentNullException.ThrowIfNull(valuesOf);
        ArgumentNullException.ThrowIfNull(calendar);

        var groups = new XlsxPivotGroups(columnCount, indexOf, Levels);
        var names = fields.Select(field => field.SourceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var column in fields.Where(Shown).GroupBy(indexOf).Where(column => column.Key >= 0).OrderBy(column => column.Key))
        {
            var values = valuesOf(column.Key);
            var writable = column.Where(field => field.IsGrouped && CanWrite(field, values)).ToList();
            var numbers = values.Where(value => value.Kind == ValueKind.Number).Select(value => value.AsNumber()).ToList();
            var plain = column.Any(field => !field.IsGrouped);
            var dates = writable.Where(field => field.DateGrouping != DateGrouping.None).ToList();
            if (dates.Count > 0) PlanDates(groups, column.Key, dates, plain, numbers, calendar, names);
            else if (writable.FirstOrDefault(field => field.NumericGroupInterval is not null) is { } ranged) PlanRange(groups, column.Key, ranged, plain, numbers, names);
            else if (writable.Count > 0) PlanDiscrete(groups, column.Key, writable, values, names);
        }

        return groups;
    }

    public bool Agree(IReadOnlyList<PivotField> left, IReadOnlyList<PivotField> right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        foreach (var column in left.Concat(right).Where(field => Shown(field) && field.IsGrouped).GroupBy(field => field.SourceColumnIndex))
        {
            var kinds = column.Select(field => (field.DateGrouping != DateGrouping.None, field.NumericGroupInterval, field.ManualGroups.Count > 0)).Distinct().Count();
            if (kinds > 1) return false;
            var manual = column.Where(field => field.ManualGroups.Count > 0).ToList();
            var mine = manual.Where(left.Contains).Select(field => string.Join('|', field.ManualGroups.Select(group => group.Name + ":" + string.Join(',', group.Items)))).ToHashSet();
            var theirs = manual.Where(right.Contains).Select(field => string.Join('|', field.ManualGroups.Select(group => group.Name + ":" + string.Join(',', group.Items)))).ToHashSet();
            if (mine.Count > 0 && theirs.Count > 0 && !mine.SetEquals(theirs)) return false;
        }
        return true;
    }

    private bool Shown(PivotField field) =>
        !field.IsCalculated && field.Area != PivotArea.Value;

    private IReadOnlyList<DateGrouping> Levels(PivotField field)
    {
        if (field.DateGrouping == DateGrouping.None) return [];
        if (field.DatePartOnly || field.DateGrouping == DateGrouping.Years) return [field.DateGrouping];
        return field.DateGrouping < DateGrouping.Days
            ? [DateGrouping.Years, DateGrouping.Days, field.DateGrouping]
            : [DateGrouping.Years, field.DateGrouping];
    }

    private string Unique(string name, HashSet<string> names)
    {
        var candidate = name;
        for (var number = 2; !names.Add(candidate); number++) candidate = name + number.ToString(CultureInfo.InvariantCulture);
        return candidate;
    }

    private void PlanDiscrete(XlsxPivotGroups groups, int column, List<PivotField> fields, IReadOnlyList<CellValue> values, HashSet<string> names)
    {
        var keys = values.Distinct().Select(PivotValues.KeyOf).ToList();
        var levels = fields
            .Select(field => (Field: field, Keys: keys.Select(key => Grouped(field, key)).ToList()))
            .OrderByDescending(level => level.Keys.Distinct(StringComparer.Ordinal).Count())
            .ToList();

        var below = keys;
        var baseIndex = column;
        var inner = Enumerable.Range(0, keys.Count).ToList();
        foreach (var (field, mapped) in levels)
        {
            var nested = inner.Zip(mapped).GroupBy(pair => pair.First).All(item => item.Select(pair => pair.Second).Distinct(StringComparer.Ordinal).Count() == 1);
            if (!nested) (below, baseIndex, inner) = (keys, column, [.. Enumerable.Range(0, keys.Count)]);

            var items = new List<string>();
            var positions = new Dictionary<string, int>(StringComparer.Ordinal);
            var map = new int[below.Count];
            for (var at = 0; at < keys.Count; at++)
            {
                if (!positions.TryGetValue(mapped[at], out var position))
                {
                    positions[mapped[at]] = position = items.Count;
                    items.Add(mapped[at]);
                }
                map[inner[at]] = position;
            }

            var name = Unique(field.DisplayName is { Length: > 0 } label ? label : field.SourceName + "2", names);
            baseIndex = groups.Add(column, new XlsxPivotGroupLevel(name, null, [.. items.Select(PivotValues.NameOf)], items, baseIndex, map) { Groups = field.ManualGroups });
            inner = [.. mapped.Select(key => positions[key])];
            below = items;
        }
    }

    private string Grouped(PivotField field, string key) =>
        field.ManualGroups.FirstOrDefault(group => group.Items.Contains(key, StringComparer.Ordinal)) is { } group ? PivotValues.TextKeyOf(group.Name) : key;

    private void PlanRange(XlsxPivotGroups groups, int column, PivotField field, bool plain, List<double> numbers, HashSet<string> names)
    {
        var interval = field.NumericGroupInterval!.Value;
        var bins = new NumericRangeBins();
        var start = field.GroupBounds?.Start ?? bins.StartOf(numbers.Min(), interval);
        var end = field.GroupBounds?.End ?? numbers.Max();
        var count = (int)Math.Floor((end - start) / interval + 1e-9) + 1;
        var items = new List<string> { "<" + Format(start) };
        for (var bin = 0; bin < count; bin++)
            items.Add(Format(start + bin * interval) + "-" + Format(start + (bin + 1) * interval));
        items.Add(">" + Format(end));
        groups.Add(column, new XlsxPivotGroupLevel(plain ? Unique(field.DisplayName ?? field.SourceName + "2", names) : null, new RangeProperties
        {
            StartNumber = start,
            EndNum = end,
            GroupInterval = interval,
            AutoStart = field.GroupBounds?.Start is null ? null : false,
            AutoEnd = field.GroupBounds?.End is null ? null : false,
        }, items, items, column));
    }

    private void PlanDates(XlsxPivotGroups groups, int column, List<PivotField> fields, bool plain, List<double> numbers, PulseOffice.Sheets.CalculationSettings calendar, HashSet<string> names)
    {
        var bounds = fields.Select(field => field.GroupBounds).FirstOrDefault(bound => bound is not null);
        var first = calendar.DateOf(bounds?.Start ?? Math.Floor(numbers.Min()));
        var last = calendar.DateOf(bounds?.End ?? Math.Floor(numbers.Max()) + 1);
        var parts = fields.SelectMany(Levels).Distinct().Order().ToList();
        foreach (var part in parts)
        {
            var items = ItemsOf(part, first, last).ToList();
            var own = fields.FirstOrDefault(field => field.DatePartOnly && field.DateGrouping == part)?.DisplayName;
            groups.Add(column, new XlsxPivotGroupLevel(
                !plain && part == parts[0] ? null : Unique(own is { Length: > 0 } ? own : NameOf(part), names),
                new RangeProperties
                {
                    GroupBy = _dateParts[part], StartDate = first, EndDate = last,
                    AutoStart = bounds?.Start is null ? null : false,
                    AutoEnd = bounds?.End is null ? null : false,
                },
                [Bound('<', first), .. items.Select(item => item.Text), Bound('>', last)],
                [null, .. items.Select(item => item.Key), null],
                column) { Part = part });
        }
    }

    private string NameOf(DateGrouping part) => part switch
    {
        DateGrouping.Years => "Years",
        DateGrouping.Days => "Days",
        _ => part.ToString(),
    };

    public IEnumerable<(string Text, string Key)> ItemsOf(DateGrouping part, DateTime first, DateTime last)
    {
        var invariant = CultureInfo.InvariantCulture;
        return part switch
        {
            DateGrouping.Years => Enumerable.Range(first.Year, Math.Max(1, last.AddDays(-1).Year - first.Year + 1)).Select(year => (year.ToString(invariant), year.ToString("0000", invariant))),
            DateGrouping.Quarters => Enumerable.Range(1, 4).Select(quarter => ("Qtr" + quarter.ToString(invariant), "T" + quarter.ToString(invariant))),
            DateGrouping.Months => Enumerable.Range(1, 12).Select(month => (invariant.DateTimeFormat.GetAbbreviatedMonthName(month), month.ToString("00", invariant))),
            DateGrouping.Days => Enumerable.Range(0, 366).Select(day => new DateTime(2000, 1, 1).AddDays(day)).Select(day => (day.ToString("d-MMM", invariant), day.ToString("MM-dd", invariant))),
            DateGrouping.Hours => Enumerable.Range(0, 24).Select(hour => (new DateTime(2000, 1, 1, hour, 0, 0).ToString("h tt", invariant), hour.ToString("00", invariant))),
            _ => Enumerable.Range(0, 60).Select(unit => (":" + unit.ToString("00", invariant), unit.ToString("00", invariant))),
        };
    }

    private string Bound(char side, DateTime date) => side + date.ToString("M/d/yyyy", CultureInfo.InvariantCulture);

    private string Format(double value) => Math.Round(value, 12).ToString("0.############", CultureInfo.InvariantCulture);

    private sealed class NumericRangeBins
    {
        public double StartOf(double number, double interval)
        {
            var ratio = number / interval;
            var nearest = Math.Round(ratio);
            var index = Math.Abs(ratio - nearest) <= 1e-9 * Math.Max(1, Math.Abs(ratio)) ? nearest : Math.Floor(ratio);
            return index * interval;
        }
    }
}

public sealed record XlsxPivotGroupLevel(string? DerivedName, RangeProperties? Range, IReadOnlyList<string> Items, IReadOnlyList<string?> Keys, int BaseIndex, IReadOnlyList<int>? Discrete = null)
{
    public DateGrouping Part { get; init; } = DateGrouping.None;

    public IReadOnlyList<PivotItemGroup> Groups { get; init; } = [];
}

public sealed class XlsxPivotGroups(int columnCount, Func<PivotField, int> indexOf, Func<PivotField, IReadOnlyList<DateGrouping>> datesOf)
{
    private readonly Dictionary<int, List<int>> _byColumn = [];
    private readonly Dictionary<int, XlsxPivotGroupLevel> _levels = [];
    private readonly Dictionary<int, Dictionary<string, int>> _positions = [];
    private readonly List<(int Column, XlsxPivotGroupLevel Level)> _derived = [];

    public int DerivedCount => _derived.Count;

    public bool HasDates(int column) => _byColumn.TryGetValue(column, out var levels) && levels.Any(level => _levels[level].Part != DateGrouping.None);

    public int Add(int column, XlsxPivotGroupLevel level)
    {
        ArgumentNullException.ThrowIfNull(level);
        var index = column;
        if (level.DerivedName is not null)
        {
            index = columnCount + _derived.Count;
            _derived.Add((column, level));
        }
        _levels[index] = level;
        if (!_byColumn.TryGetValue(column, out var levels)) _byColumn[column] = levels = [];
        levels.Add(index);
        return index;
    }

    public XlsxPivotGroupLevel? LevelOf(int index) => _levels.GetValueOrDefault(index);

    public bool IsDerived(int index) => index >= columnCount && index - columnCount < _derived.Count;

    public int ColumnOf(int index) => IsDerived(index) ? _derived[index - columnCount].Column : index;

    public int PositionOf(int index, string key)
    {
        if (!_levels.TryGetValue(index, out var level)) return -1;
        if (!_positions.TryGetValue(index, out var positions))
        {
            _positions[index] = positions = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var at = 0; at < level.Keys.Count; at++)
                if (level.Keys[at] is { } known) positions.TryAdd(known, at);
        }
        return positions.GetValueOrDefault(key, -1);
    }

    public IReadOnlyList<int> Expand(PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var column = indexOf(field);
        if (column < 0) return [];
        if (!field.IsGrouped || !_byColumn.TryGetValue(column, out var levels)) return [column];
        if (field.DateGrouping != DateGrouping.None)
            return [.. datesOf(field).Select(part => levels.Where(level => _levels[level].Part == part).DefaultIfEmpty(column).First())];
        if (field.ManualGroups.Count > 0)
            return [levels.Where(level => _levels[level].Groups.SequenceEqual(field.ManualGroups)).DefaultIfEmpty(column).First()];
        return [levels[0]];
    }

    public FieldGroup? GroupOf(int column)
    {
        if (!_byColumn.TryGetValue(column, out var levels)) return null;
        return _levels.TryGetValue(column, out var own)
            ? Group(own, ParentOf(column, 0))
            : new FieldGroup { ParentId = (uint)levels[0], Base = (uint)column };
    }

    public IEnumerable<CacheField> DerivedFields() =>
        _derived.Select((entry, at) => new CacheField(Group(entry.Level, ParentOf(entry.Column, _byColumn[entry.Column].IndexOf(columnCount + at))))
        {
            Name = entry.Level.DerivedName,
            NumberFormatId = 0,
            DatabaseField = false,
        });

    private uint? ParentOf(int column, int position)
    {
        var levels = _byColumn[column];
        return position + 1 < levels.Count ? (uint)levels[position + 1] : null;
    }

    private FieldGroup Group(XlsxPivotGroupLevel level, uint? parent)
    {
        var items = new GroupItems(level.Items.Select(item => new StringItem { Val = item })) { Count = (uint)level.Items.Count };
        if (level.Discrete is { } discrete)
            return new FieldGroup(new DiscreteProperties(discrete.Select(at => new FieldItem { Val = (uint)at })) { Count = (uint)discrete.Count }, items)
            { Base = (uint)level.BaseIndex, ParentId = parent };
        return new FieldGroup((RangeProperties)level.Range!.CloneNode(true), items) { Base = (uint)level.BaseIndex, ParentId = parent };
    }
}
