using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing.Tables;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Formatting;
using CellTextDirection = PulseOffice.Documents.Blocks.CellTextDirection;

namespace PulseOffice.Documents.UI.ObjectFormatting;

public sealed class FolioTableFormatTarget(FolioEditor editor, TableSelection at, FolioTableEditing editing, IFormatEditRounds rounds) : ITableFormatTarget
{
    public static readonly IReadOnlyList<string> DirectionKeys =
        ["folio.table.properties.direction.horizontal", "folio.table.properties.direction.toptobottom", "folio.table.properties.direction.bottomtotop"];

    private static readonly CellTextDirection[] Directions = [CellTextDirection.Horizontal, CellTextDirection.TopToBottom, CellTextDirection.BottomToTop];

    private const double PointsPerCentimetre = 72 / 2.54;
    private const double DefaultSidePadding = 5.7;
    private const double DefaultRowHeight = 18;

    public string Identity => $"folio-table:{at.Table.Id}:{at.At.Row}:{at.At.Column}";

    public object State => Table;

    public EmbeddedObject? Content => null;

    public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
    {
    }

    private TableSelection? Current => editor.TableAt() is { } now && now.Table.Id == at.Table.Id ? now : null;

    public TableFormatValues Table
    {
        get
        {
            var selection = Current ?? at;
            var table = selection.Table;
            var row = table.Rows[Math.Clamp(selection.At.Row, 0, table.Rows.Count - 1)];
            var cell = table.Cell(selection.At.Row, selection.At.Column);
            var column = selection.Range.Left;
            var padding = cell.Padding ?? new CellPadding(0, 0, DefaultSidePadding, DefaultSidePadding);
            return new TableFormatValues
            {
                RowHeight = Math.Round((row.Height?.ToPoints() ?? DefaultRowHeight) / PointsPerCentimetre, 2),
                RowHeightAtLeast = row.Height is null || row.MinimumHeight,
                ColumnWidth = column < table.Columns.Count ? Math.Round(table.Columns[column].ToPoints() / PointsPerCentimetre, 2) : null,
                Padding = new TableCellPadding(padding.Left, padding.Right, padding.Top, padding.Bottom),
                Direction = Math.Max(0, Array.IndexOf(Directions, cell.TextDirection)),
                DirectionKeys = DirectionKeys,
            };
        }
    }

    public void ChangeTable(string field, TableFormatValues values)
    {
        if (editor.ReadOnly() || Current is not { } selection) return;
        var now = Table;
        using (editor.History.BeginTransaction("table-format", rounds.Key(Identity, field)))
        {
            if (values.RowHeight != now.RowHeight || values.RowHeightAtLeast != now.RowHeightAtLeast)
                editing.Geometry.SetRowHeight(editor.Document, editor.History, selection,
                    (values.RowHeight ?? now.RowHeight ?? DefaultRowHeight / PointsPerCentimetre) * PointsPerCentimetre, values.RowHeightAtLeast ?? true);
            if (values.ColumnWidth is { } width && width != now.ColumnWidth)
                editor.Cells.ResizeColumn(selection.Table, selection.Range.Left, width * PointsPerCentimetre);
            if (values.Padding is { } padding && padding != now.Padding)
                editing.Formatting.SetPadding(editor.Document, editor.History, selection, new CellPadding(padding.Top, padding.Bottom, padding.Left, padding.Right));
            if (values.Direction is { } direction && direction != now.Direction && direction >= 0 && direction < Directions.Length)
                editing.Formatting.SetTextDirection(editor.Document, editor.History, selection, Directions[direction]);
        }
        Settle();
    }

    public void Insert(bool rows, int count, bool after)
    {
        if (editor.ReadOnly() || Current is not { } selection) return;
        rounds.Close();
        using (editor.History.BeginTransaction(rows ? "insert-table-rows" : "insert-table-columns"))
            for (var index = 0; index < Math.Clamp(count, 1, 99); index++)
            {
                if (rows) editing.Tables.InsertRow(editor.Document, editor.History, selection.At with { Row = after ? selection.Range.Bottom : selection.Range.Top }, after);
                else editing.Tables.InsertColumn(editor.Document, editor.History, selection.At with { Column = after ? selection.Range.Right : selection.Range.Left }, after);
            }
        rounds.Close();
        Settle();
    }

    private void Settle()
    {
        editor.Normalize();
        editor.Select(editor.Anchor, editor.Caret);
    }
}
