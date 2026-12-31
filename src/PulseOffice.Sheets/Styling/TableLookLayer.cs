using PulseOffice.Document.Commands;
using PulseOffice.Document.Tables;
using PulseOffice.Foundation.Colors;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Styling;

public interface ITableLookLayer
{
    void Lay(Workbook workbook, DatabaseRange? before, DatabaseRange after, UndoStack? history = null, string label = "");

    void Refresh(Workbook workbook, int sheetIndex, IReadOnlyList<CellRange>? areas = null, UndoStack? history = null, string label = "");
}

public sealed class TableLookLayer(ITableStylePresets presets) : ITableLookLayer
{
    private readonly SelectionWorkArea _workArea = new();

    public void Refresh(Workbook workbook, int sheetIndex, IReadOnlyList<CellRange>? areas = null, UndoStack? history = null, string label = "")
    {
        ArgumentNullException.ThrowIfNull(workbook);
        foreach (var table in workbook.DatabaseRanges.All.Where(table => table.SheetIndex == sheetIndex).ToList())
            if (areas is null || areas.Any(table.Range.IntersectsWith)) Lay(workbook, table, table, history, label);
    }

    public void Lay(Workbook workbook, DatabaseRange? before, DatabaseRange after, UndoStack? history = null, string label = "")
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(after);
        if (after.SheetIndex < 0 || after.SheetIndex >= workbook.Sheets.Count || PlaceOf(after) is not { } next) return;

        var sheet = workbook.Sheets[after.SheetIndex];
        var previous = before is null ? null : PlaceOf(before);
        var changes = new List<(CellAddress Address, int? Before, int After)>();
        workbook.InBulk(() =>
        {
            foreach (var address in Covered(sheet, before?.Range, after.Range))
            {
                var look = next.At(address) ?? Facets.Plain;
                var current = workbook.Styles.Get(sheet.StyleIdAt(address));
                var style = workbook.Styles.Intern(Layered(current, previous?.At(address), look, previous?.Look));
                if (style == sheet.StyleIdAt(address)) continue;
                changes.Add((address, sheet.OwnStyleAt(address), style));
                sheet.SetStyle(address, style);
            }
        });

        if (changes.Count == 0) return;
        history?.Push(new DelegateAction(label,
            redo: () => { foreach (var change in changes) sheet.SetStyle(change.Address, change.After); },
            undo: () => { foreach (var change in changes) sheet.SetOwnStyle(change.Address, change.Before); }));
    }

    private IEnumerable<CellAddress> Covered(Worksheet sheet, CellRange? before, CellRange after)
    {
        var inside = _workArea.Bound(after, sheet.UsedRange())?.Cells() ?? [];
        return before is not { } old || after.Contains(old.Start) && after.Contains(old.End)
            ? inside
            : inside.Concat((_workArea.Bound(old, sheet.UsedRange())?.Cells() ?? []).Where(address => !after.Contains(address)));
    }

    private Place? PlaceOf(DatabaseRange table) =>
        presets.Find(table.StyleName ?? string.Empty) is { } look
            ? new Place(look, table.Range, table.HasHeader, (table.Banding ?? TableBanding.None) with { LastRow = table.HasTotalsRow })
            : null;

    private CellStyle Layered(CellStyle current, Facets? before, Facets after, TableLook? previous)
    {
        var fills = previous is null ? [] : Fills(previous);
        var line = previous is null ? BorderEdge.None : Line(previous);
        var laid = previous is not null && (current.BackgroundHex is { } shown && fills.Contains(shown) || Edges(current.Borders).Any(edge => Drawn(edge, line)));

        return current with
        {
            Font = current.Font with
            {
                Bold = current.Font.Bold == (before?.Bold ?? false) || !current.Font.Bold && !laid ? after.Bold : current.Font.Bold,
                ColorHex = Same(current.Font.ColorHex, CellFont.Default.ColorHex) || before?.Ink is { } ink && Same(current.Font.ColorHex, ink)
                    ? after.Ink ?? CellFont.Default.ColorHex
                    : current.Font.ColorHex,
            },
            BackgroundHex = current.BackgroundHex is { } fill && !fills.Contains(fill) ? fill : after.Fill,
            Borders = current.Borders with
            {
                Left = Edge(current.Borders.Left, line, after.Borders.Left),
                Top = Edge(current.Borders.Top, line, after.Borders.Top),
                Right = Edge(current.Borders.Right, line, after.Borders.Right),
                Bottom = Edge(current.Borders.Bottom, line, after.Borders.Bottom),
            },
        };
    }

    private BorderEdge Edge(BorderEdge current, BorderEdge line, BorderEdge look) => !current.IsVisible || Drawn(current, line) ? look : current;

    private bool Drawn(BorderEdge edge, BorderEdge line) => edge.IsVisible && edge.Style == line.Style && Same(edge.ColorHex, line.ColorHex);

    private IEnumerable<BorderEdge> Edges(CellBorders borders) => [borders.Left, borders.Top, borders.Right, borders.Bottom];

    private HashSet<string> Fills(TableLook look) =>
        new[] { look.HeaderFill, look.BandFill, look.BodyFill }.OfType<uint>().Select(Hex).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private bool Same(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static string Hex(uint argb) => new ArgbColor(argb).ToHashedHex();

    private static BorderEdge Line(TableLook look) =>
        new(look.BorderWidth >= 1 ? BorderStyle.Medium : BorderStyle.Thin, Hex(look.BorderColor), Twip.FromPoints(look.BorderWidth));

    private sealed record Facets(bool Bold, string? Ink, string? Fill, CellBorders Borders)
    {
        public static readonly Facets Plain = new(false, null, null, CellBorders.None);
    }

    private sealed record Place(TableLook Look, CellRange Range, bool HasHeader, TableBanding Banding)
    {
        public Facets? At(CellAddress address)
        {
            if (!Range.Contains(address)) return null;
            var row = address.Row - Range.Start.Row;
            var column = address.Column - Range.Start.Column;
            var header = HasHeader && row == 0;
            var body = row - (HasHeader ? 1 : 0);
            var last = address.Row == Range.End.Row;
            var fill = header ? Look.HeaderFill
                : Banding.BandsRow(body) ? Look.BandFill
                : Banding.BandsColumn(column) ? Look.BandFill ?? Look.BodyFill
                : Look.BodyFill;
            return new Facets(
                header ? Look.HeaderBold : Banding.Emphasizes(body, column, Range.RowCount - (HasHeader ? 1 : 0), Range.ColumnCount),
                header && Look.HeaderInk is { } ink ? Hex(ink) : null,
                fill is { } color ? Hex(color) : null,
                Borders(row == 0, header || last, !header && Banding.LastRow && last));
        }

        private CellBorders Borders(bool first, bool closing, bool total)
        {
            var line = Line(Look);
            return Look.InnerLines
                ? new CellBorders(line, line, line, line)
                : new CellBorders(BorderEdge.None, first || total ? line : BorderEdge.None, BorderEdge.None, closing ? line : BorderEdge.None);
        }
    }
}
