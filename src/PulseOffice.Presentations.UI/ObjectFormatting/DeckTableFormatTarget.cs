using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Presentations.UI.ObjectFormatting;

public sealed record DeckTableFormatServices(IDeckTableCellLayout CellLayout, ITableStructure Structure, IColumnWidths Widths, ITableRowMeasure Rows);

public sealed class DeckTableFormatTarget(DeckTarget target, Slide slide, string id, IFormatEditRounds rounds, ITextCatalog texts, DeckTableFormatServices services)
    : DeckObjectFormatTarget(target, slide, id, rounds, texts), ITableFormatTarget
{
    public static readonly IReadOnlyList<string> DirectionKeys =
        ["deck.table.cellLayout.horizontal", "deck.table.cellLayout.down", "deck.table.cellLayout.up", "deck.table.cellLayout.stacked"];

    private const double PointsPerCentimetre = 72 / 2.54;
    private const double MinimumFraction = 0.02;

    private DataTableObject? Data => Element is ObjectElement { Content: DataTableObject table } ? table : null;

    private TableCellRange? Cells =>
        Deck.Options.TableCells is { } cells && cells.ElementId == Id ? cells.Range : null;

    object IFormatTarget.State => (State, Cells);

    public TableFormatValues Table
    {
        get
        {
            if (Data is not { } table) return new TableFormatValues();
            var layout = services.CellLayout.Of(table, Cells);
            var (row, column) = Position(table);
            return new TableFormatValues
            {
                RowHeight = Math.Round(TableMetrics.RowHeight(table, row) / PointsPerCentimetre, 2),
                ColumnWidth = Math.Round(Fractions(table)[column] * Element.Bounds.Width.ToCentimeters(), 2),
                Padding = new TableCellPadding(layout.Margins.Left, layout.Margins.Right, layout.Margins.Top, layout.Margins.Bottom),
                Direction = (int)layout.Direction,
                DirectionKeys = DirectionKeys,
            };
        }
    }

    public void ChangeTable(string field, TableFormatValues values)
    {
        if (Element is not ObjectElement { Content: DataTableObject table } element) return;
        var now = Table;
        var changed = table;
        var bounds = element.Bounds;
        var (row, column) = Position(table);
        if (values.RowHeight is { } height && height != now.RowHeight)
        {
            var heights = Enumerable.Range(0, Displayed(table)).Select(index => TableMetrics.RowHeight(table, index)).ToArray();
            heights[row] = Math.Clamp(height, 0.05, TableFormatSections.MaximumCentimetres) * PointsPerCentimetre;
            changed = changed with { Layout = changed.Layout with { RowHeights = heights } };
            bounds = bounds with { Height = new Twip((int)Math.Round(TableMetrics.TotalHeight(changed) * 20)) };
        }
        if (values.ColumnWidth is { } width && width != now.ColumnWidth && bounds.Width.ToCentimeters() > 0)
        {
            var fractions = services.Widths.Resize(Fractions(table), column, width / bounds.Width.ToCentimeters(), MinimumFraction);
            changed = changed with { Layout = changed.Layout with { ColumnFractions = services.Widths.Normalize(fractions) } };
        }
        if ((values.Padding is { } padding && padding != now.Padding) || (values.Direction is { } direction && direction != now.Direction))
        {
            var chosen = values.Padding ?? now.Padding!;
            var chosenDirection = values.Direction is { } index && Enum.IsDefined((CellTextDirection)index) ? (CellTextDirection)index : CellTextDirection.Horizontal;
            changed = services.CellLayout.Apply(changed, Cells,
                new DeckCellLayout(new TableCellMargins(chosen.Left, chosen.Right, chosen.Top, chosen.Bottom), chosenDirection));
        }
            var fitted = services.Rows.Heights(changed, bounds.Width.Value / 20.0, 0);
            var grown = Enumerable.Range(0, Displayed(changed)).Select(index => Math.Max(TableMetrics.RowHeight(changed, index), index < fitted.Count ? fitted[index] : 0)).ToArray();
            if (!grown.SequenceEqual(Enumerable.Range(0, Displayed(changed)).Select(index => TableMetrics.RowHeight(changed, index))))
            {
                changed = changed with { Layout = changed.Layout with { RowHeights = grown } };
                bounds = bounds with { Height = new Twip((int)Math.Round(TableMetrics.TotalHeight(changed) * 20)) };
            }
        if (ReferenceEquals(changed, table)) return;
        Replace(field, element with { Content = changed, Bounds = bounds }, "deck.action.editTable");
    }

    public void Insert(bool rows, int count, bool after)
    {
        if (Element is not ObjectElement { Content: DataTableObject table } element) return;
        var changed = table;
        for (var index = 0; index < Math.Clamp(count, 1, 99); index++)
        {
            if (rows)
            {
                var span = Cells?.DataRows(changed.Snapshot.Rows.Count);
                changed = services.Structure.InsertRow(changed, after ? (span?.Last ?? changed.Snapshot.Rows.Count - 1) + 1 : span?.First ?? 0);
            }
            else
            {
                var span = Cells?.Columns(changed.Snapshot.Columns.Count);
                var at = after ? (span?.Last ?? changed.Snapshot.Columns.Count - 1) + 1 : span?.First ?? 0;
                changed = services.Structure.InsertColumn(changed, at,
                    new DataColumn(string.Empty, DataValueKind.Text));
            }
        }
        var bounds = rows ? element.Bounds with { Height = new Twip((int)Math.Round(TableMetrics.TotalHeight(changed) * 20)) } : element.Bounds;
        Rounds.Close();
        Replace(rows ? "insertRows" : "insertColumns", element with { Content = changed, Bounds = bounds }, "deck.action.editTable");
        Rounds.Close();
    }

    private (int Row, int Column) Position(DataTableObject table)
    {
        var cells = Cells;
        var row = cells is { } range ? range.Top + (table.Style.HeaderRow ? 1 : 0) : 0;
        var column = cells is { } chosen ? chosen.Left : 0;
        return (Math.Clamp(row, 0, Math.Max(0, Displayed(table) - 1)), Math.Clamp(column, 0, Math.Max(0, table.Snapshot.Columns.Count - 1)));
    }

    private static int Displayed(DataTableObject table) => table.Snapshot.Rows.Count + (table.Style.HeaderRow ? 1 : 0);

    private static IReadOnlyList<double> Fractions(DataTableObject table)
    {
        var count = Math.Max(1, table.Snapshot.Columns.Count);
        return table.Layout.ColumnFractions.Count == count ? table.Layout.ColumnFractions : [.. Enumerable.Repeat(1.0 / count, count)];
    }
}
