using System.Runtime.CompilerServices;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public sealed class SnapshotPivotSource : IPivotSource
{
    private readonly IPivotSource _live;
    private readonly CellValue[]?[] _columns;
    private readonly bool?[] _dates;

    public SnapshotPivotSource(IPivotSource live)
    {
        _live = live ?? throw new ArgumentNullException(nameof(live));
        Headers = live.Headers;
        RowCount = live.RowCount;
        DateEpoch = live.DateEpoch;
        _columns = new CellValue[]?[Headers.Count];
        _dates = new bool?[Headers.Count];
    }

    public IReadOnlyList<string> Headers { get; }

    public int RowCount { get; }

    public DateOnly? DateEpoch { get; }

    public CellValue ValueAt(int row, int column)
    {
        if (column < 0 || column >= _columns.Length) return _live.ValueAt(row, column);
        return (_columns[column] ??= Load(column))[row];
    }

    public bool IsDateColumn(int column) =>
        column < 0 || column >= _dates.Length ? _live.IsDateColumn(column) : _dates[column] ??= _live.IsDateColumn(column);

    private CellValue[] Load(int column)
    {
        var values = new CellValue[RowCount];
        for (var row = 0; row < values.Length; row++) values[row] = _live.ValueAt(row, column);
        return values;
    }
}

public sealed class SnapshotPivotSources(IPivotSources live, IPivotSourceBinding? binding = null) : IPivotSources
{
    private readonly IPivotSourceBinding _binding = binding ?? new PivotSourceBinding();

    private const int KeptPerSheet = 4;

    private readonly ConditionalWeakTable<Worksheet, List<Entry>> _entries = [];

    private readonly ConditionalWeakTable<PivotRecordCache, SnapshotPivotSource> _external = [];

    public IPivotSource? Open(Workbook workbook, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(definition);
        definition = _binding.Bind(workbook, definition);

        if (live.Open(workbook, definition) is not { } source) return null;
        if (definition.ExternalSource is { } external) return _external.GetValue(external.Cache, _ => new SnapshotPivotSource(source));
        if (workbook.FindSheet(definition.SourceSheet) is not { } sheet) return source;

        var entries = _entries.GetOrCreateValue(sheet);
        lock (entries)
        {
            if (entries.FirstOrDefault(entry => entry.Range == definition.SourceRange) is { } known)
            {
                if (known.Fresh && known.Source.DateEpoch == source.DateEpoch) return known.Source;
                known.Drop();
                entries.Remove(known);
            }
            if (entries.Count >= KeptPerSheet)
            {
                entries[0].Drop();
                entries.RemoveAt(0);
            }

            var added = new Entry(sheet, definition.SourceRange, new SnapshotPivotSource(source));
            entries.Add(added);
            return added.Source;
        }
    }

    public long RevisionOf(Workbook workbook, PivotDefinition definition) => live.RevisionOf(workbook, definition);

    private sealed class Entry
    {
        private readonly Worksheet _sheet;
        private readonly long _revision;
        private long _touches;
        private bool _changed;

        public Entry(Worksheet sheet, CellRange range, SnapshotPivotSource source)
        {
            _sheet = sheet;
            Range = range;
            Source = source;
            _revision = sheet.Revision;
            sheet.CellTouched += OnTouched;
            sheet.ContentChanged += OnChanged;
        }

        public CellRange Range { get; }

        public SnapshotPivotSource Source { get; }

        public bool Fresh => !_changed && _sheet.Revision == _revision + _touches;

        public void Drop()
        {
            _sheet.CellTouched -= OnTouched;
            _sheet.ContentChanged -= OnChanged;
        }

        private void OnTouched(Worksheet sheet, CellAddress address) => _touches++;

        private void OnChanged(Worksheet sheet, CellAddress address)
        {
            if (Range.Contains(address)) _changed = true;
        }
    }
}
