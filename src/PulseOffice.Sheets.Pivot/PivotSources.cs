using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public sealed class CachedPivotSource(PivotRecordCache cache) : IPivotSource
{
    public IReadOnlyList<string> Headers => cache.Headers;

    public int RowCount => cache.Records.Count;

    public CellValue ValueAt(int row, int column) =>
        row >= 0 && row < cache.Records.Count && column >= 0 && column < cache.Records[row].Count
            ? cache.Records[row][column]
            : CellValue.Empty;

    public bool IsDateColumn(int column) => cache.DateColumns.Contains(column);
}

public interface IPivotSources
{
    IPivotSource? Open(Workbook workbook, PivotDefinition definition);

    long RevisionOf(Workbook workbook, PivotDefinition definition);
}

public sealed class PivotSources(IPivotSourceBinding? binding = null) : IPivotSources
{
    private readonly IPivotSourceBinding _binding = binding ?? new PivotSourceBinding();

    public IPivotSource? Open(Workbook workbook, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(definition);
        definition = _binding.Bind(workbook, definition);

        if (definition.ExternalSource is { } external)
            return external.Cache.HasRecords ? new CachedPivotSource(external.Cache) : null;

        return workbook.FindSheet(definition.SourceSheet) is { } sheet ? new RangePivotSource(sheet, definition.SourceRange) : null;
    }

    public long RevisionOf(Workbook workbook, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(definition);

        if (definition.IsExternal) return 0;
        definition = _binding.Bind(workbook, definition);
        return workbook.FindSheet(definition.SourceSheet)?.Revision ?? -1;
    }
}
