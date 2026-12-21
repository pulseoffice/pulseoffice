using System.Globalization;
using PulseOffice.Sheets.Pivot;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfPivotLevelNames
{
    private readonly Dictionary<PivotField, string> _names = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PivotField, string> _bases = new(ReferenceEqualityComparer.Instance);

    public OdfPivotLevelNames(PivotDefinition pivot)
    {
        ArgumentNullException.ThrowIfNull(pivot);
        var taken = pivot.Fields.Select(field => field.SourceName).ToHashSet(StringComparer.Ordinal);
        foreach (var column in pivot.Fields.Where(field => !field.IsCalculated && field.Area != PivotArea.Value).GroupBy(field => field.SourceName, StringComparer.Ordinal))
        {
            var plain = column.Any(field => !field.IsGrouped);
            var grouped = column.Where(field => field.IsGrouped)
                .OrderBy(field => field.DateGrouping)
                .ThenBy(field => field.Area == PivotArea.Unused)
                .ThenByDescending(field => field.AreaOrder)
                .ToList();
            var below = column.Key;
            for (var at = 0; at < grouped.Count; at++)
            {
                var field = grouped[at];
                if (at == 0 && !plain && (field.ManualGroups.Count == 0 || field.DisplayName is null)) continue;
                var name = Unique(field.DisplayName is { Length: > 0 } label ? label : field.DateGrouping != DateGrouping.None ? field.DateGrouping.ToString() : column.Key + "2", taken);
                _names[field] = name;
                _bases[field] = field.ManualGroups.Count > 0 && Nested(grouped, at) ? below : column.Key;
                if (field.ManualGroups.Count > 0) below = name;
            }
        }
    }

    public string Of(PivotField field) => _names.GetValueOrDefault(field, field.SourceName);

    public string? BaseOf(PivotField field) => _bases.GetValueOrDefault(field);

    public IReadOnlyList<PivotItemGroup> GroupsOver(PivotDefinition pivot, PivotField field)
    {
        if (BaseOf(field) is not { } below || pivot.Fields.FirstOrDefault(known => _names.GetValueOrDefault(known) == below) is not { } inner) return field.ManualGroups;
        return [.. field.ManualGroups.Select(group =>
        {
            var gathered = inner.ManualGroups.Where(known => known.Items.All(group.Items.Contains)).ToList();
            var covered = gathered.SelectMany(known => known.Items).ToHashSet(StringComparer.Ordinal);
            return new PivotItemGroup(group.Name, [.. gathered.Select(known => PivotValues.TextKeyOf(known.Name)), .. group.Items.Where(item => !covered.Contains(item))]);
        })];
    }

    private bool Nested(List<PivotField> grouped, int at) =>
        at > 0 && grouped[at - 1].ManualGroups.All(inner =>
            grouped[at].ManualGroups.All(outer => inner.Items.All(outer.Items.Contains) || !inner.Items.Any(outer.Items.Contains)));

    private string Unique(string name, HashSet<string> taken)
    {
        var candidate = name;
        for (var number = 2; !taken.Add(candidate); number++) candidate = name + number.ToString(CultureInfo.InvariantCulture);
        return candidate;
    }
}

internal sealed class OdfPivotItemNames
{
    public string NameOf(PivotField field, string key)
    {
        if (!field.DatePartOnly) return PivotValues.NameOf(key);
        return field.DateGrouping switch
        {
            DateGrouping.Quarters when key.StartsWith('T') => "Q" + key[1..],
            DateGrouping.Months when int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var month) && month is >= 1 and <= 12
                => CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month),
            _ => PivotValues.NameOf(key),
        };
    }

    public IEnumerable<string> KeysOf(DateGrouping grouping, bool part, string name)
    {
        if (part && grouping == DateGrouping.Quarters && name.StartsWith('Q')) return ["T" + name[1..]];
        if (part && grouping == DateGrouping.Months && Array.IndexOf(CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames, name) is var month and >= 0 and < 12)
            return [(month + 1).ToString("00", CultureInfo.InvariantCulture)];
        return new[] { name, PivotValues.TextKeyOf(name) }.Distinct(StringComparer.Ordinal);
    }
}
