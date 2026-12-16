using PulseOffice.Sheets.Addressing;
using Sheet = PulseOffice.Sheets.Worksheet;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxHiddenRowTail
{
    public int? Start(Sheet sheet)
    {
        var runs = sheet.Layout.RowHeights.Runs;
        if (runs.Count == 0) return null;
        var last = runs[^1];
        if (last.Last < CellAddress.MaxRows - 1 || last.Value.Value > 0) return null;
        var occupied = new[]
        {
            sheet.LastUsedRow,
            sheet.Layout.AutomaticRowHeights.Runs.Select(run => run.Last).DefaultIfEmpty(-1).Max(),
            sheet.Layout.OptimalRows.Runs.Select(run => run.Last).DefaultIfEmpty(-1).Max(),
            sheet.Layout.RowStyles.Runs.Select(run => run.Last).DefaultIfEmpty(-1).Max(),
            sheet.Layout.StyleBlocks.LastRow,
            sheet.RowGroups.Select(group => group.Last).DefaultIfEmpty(-1).Max(),
        }.Max();
        var start = Math.Max(last.First, occupied + 1);
        return start < CellAddress.MaxRows ? start : null;
    }

    public IEnumerable<int> WrittenHeightRows(Sheet sheet, int? tail)
    {
        var limit = tail ?? CellAddress.MaxRows;
        foreach (var run in sheet.Layout.RowHeights.Runs)
        {
            if (run.First >= limit) break;
            for (var row = run.First; row <= Math.Min(run.Last, limit - 1); row++) yield return row;
        }
        if (tail is { } visible)
            for (var row = 0; row < visible; row++) yield return row;
    }

    public void HideUnlisted(Sheet target, IReadOnlyCollection<int> listed)
    {
        var first = 0;
        foreach (var row in listed.Order())
        {
            if (row > first) target.Layout.HideRows(first, row - 1);
            first = row + 1;
        }
        if (first < CellAddress.MaxRows) target.Layout.HideRows(first, CellAddress.MaxRows - 1);
    }
}
