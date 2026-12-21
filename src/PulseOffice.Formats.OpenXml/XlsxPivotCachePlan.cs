using PulseOffice.Document.Slicers;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Pivot.Slicers;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxPivotSlicedFields
{
    private readonly SlicerFields _fields = new();
    private readonly PivotSources _sources = new();
    private readonly Workbook _workbook;
    private readonly List<DataFilterObject> _slicers;

    public XlsxPivotSlicedFields(Workbook workbook)
    {
        _workbook = workbook;
        _slicers = [.. workbook.Sheets.SelectMany(sheet => sheet.Objects).Select(placed => placed.Content).OfType<DataFilterObject>()];
    }

    public IReadOnlyList<DataFilterObject> Slicers => _slicers;

    public bool IsSliced(PivotDefinition pivot) => _slicers.Any(slicer => slicer.Target.PivotIds.Contains(pivot.Id));

    public PivotField? Resolve(PivotDefinition pivot, SlicerTarget target) =>
        _fields.Find(pivot, target) ?? (_sources.Open(_workbook, pivot) is { } source ? _fields.Resolve(pivot, source, target) : null);

    public IReadOnlyList<PivotField> ShownIn(PivotDefinition pivot)
    {
        var shown = pivot.Fields.Where(field => !field.IsCalculated
            && (field.Area is PivotArea.Row or PivotArea.Column or PivotArea.Filter || field.Area == PivotArea.Unused && field.ExcludedValues.Count > 0)).ToList();
        foreach (var slicer in _slicers.OfType<SlicerObject>().Where(slicer => slicer.Target.PivotIds.Contains(pivot.Id)))
            if (Resolve(pivot, slicer.Target) is { } field && !shown.Exists(known => known.SourceName == field.SourceName && _fields.LevelOf(known) == slicer.Target.Level)) shown.Add(field);
        return shown;
    }
}

internal sealed class XlsxPivotCachePlan(XlsxPivotGroupWriter groups, XlsxPivotSlicedFields sliced)
{
    public IReadOnlyList<IReadOnlyList<PivotDefinition>> Buckets(Workbook workbook, IReadOnlyList<PivotDefinition> pivots)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(pivots);
        var buckets = new List<List<PivotDefinition>>();
        foreach (var pivot in pivots)
        {
            var home = sliced.IsSliced(pivot) ? buckets.Find(bucket => bucket.Exists(member => Linked(member, pivot)) && bucket.TrueForAll(member => Shares(member, pivot))) : null;
            if (home is null) buckets.Add([pivot]);
            else home.Add(pivot);
        }
        return buckets;
    }

    private bool Linked(PivotDefinition left, PivotDefinition right) =>
        sliced.Slicers.Any(slicer => slicer.Target.PivotIds.Contains(left.Id) && slicer.Target.PivotIds.Contains(right.Id));

    private bool Shares(PivotDefinition left, PivotDefinition right) =>
        !left.IsExternal && !right.IsExternal
        && string.Equals(left.SourceSheet, right.SourceSheet, StringComparison.OrdinalIgnoreCase) && left.SourceRange == right.SourceRange
        && Calculated(left).SequenceEqual(Calculated(right))
        && groups.Agree(sliced.ShownIn(left), sliced.ShownIn(right));

    private IEnumerable<(string, string?)> Calculated(PivotDefinition pivot) =>
        pivot.Fields.Where(field => field.IsCalculated).Select(field => (field.SourceName, field.Formula));
}

public sealed class XlsxWrittenPivots
{
    private readonly Dictionary<string, XlsxWrittenPivot> _written = [];

    internal void Add(PivotDefinition pivot, XlsxWrittenPivot written) => _written[pivot.Id] = written;

    internal XlsxWrittenPivot? Of(string pivotId) => _written.GetValueOrDefault(pivotId);
}

internal sealed record XlsxWrittenPivot(uint CacheId, IReadOnlyList<XlsxPivotCacheColumn> Columns, XlsxPivotGroups Groups, Func<PivotField, int> ColumnOf)
{
    public (string Name, IReadOnlyList<string?> Keys)? CacheFieldOf(PivotField field)
    {
        if (Groups.Expand(field) is not { Count: > 0 } levels) return null;
        var index = levels[^1];
        var name = Groups.IsDerived(index) ? Groups.LevelOf(index)!.DerivedName! : Columns[index].Name;
        return (name, Groups.LevelOf(index)?.Keys ?? [.. Columns[index].Items.Select(value => (string?)PivotValues.KeyOf(value))]);
    }
}
