using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;

namespace PulseOffice.Data.UI;

public interface ITableRowFit
{
    IReadOnlyList<double> Heights(DataTableObject table, double width, CultureInfo culture, double limit = double.PositiveInfinity);

    DataTableObject Fitted(DataTableObject table, double width, CultureInfo culture);
}

public sealed class TableRowFit(ITableCellDrafts drafts, ITableCellLines lines, ITableCellBox box, ITableColumnWidths columns) : ITableRowFit
{
    private const double Tolerance = 1;

    private const double Roomy = 1_000_000;

    private readonly ConditionalWeakTable<DataTableObject, Measured> _known = [];

    private sealed record Measured(double Width, double Limit, string Culture, IReadOnlyList<double> Heights)
    {
        public DataTableObject? Fitted { get; set; }
    }

    public TableRowFit() : this(new TableCellDrafts(), new TableCellLines(new TableCellRichText(new TableCellTextStyles())), new TableCellBox(), new TableColumnWidths())
    {
    }

    public IReadOnlyList<double> Heights(DataTableObject table, double width, CultureInfo culture, double limit = double.PositiveInfinity) =>
        Measure(table, width, culture, limit).Heights;

    public DataTableObject Fitted(DataTableObject table, double width, CultureInfo culture)
    {
        var measured = Measure(table, width, culture, double.PositiveInfinity);
        return measured.Fitted ??= Enumerable.Range(0, measured.Heights.Count).All(row => measured.Heights[row] == TableMetrics.RowHeight(table, row))
            ? table
            : table with { Layout = table.Layout with { RowHeights = measured.Heights } };
    }

    private Measured Measure(DataTableObject table, double width, CultureInfo culture, double limit)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(culture);
        if (_known.TryGetValue(table, out var known) && Math.Abs(known.Width - width) < 0.05 && known.Limit == limit && known.Culture == culture.Name) return known;
        var measured = new Measured(width, limit, culture.Name, Grown(table, width, culture, limit));
        _known.AddOrUpdate(table, measured);
        return measured;
    }

    private IReadOnlyList<double> Grown(DataTableObject table, double width, CultureInfo culture, double limit)
    {
        var count = table.Snapshot.Rows.Count + (table.Style.HeaderRow ? 1 : 0);
        var heights = Enumerable.Range(0, count).Select(row => TableMetrics.RowHeight(table, row)).ToArray();
        if (table.Snapshot.Columns.Count == 0 || !(width > 0)) return heights;

        var widths = columns.Of(table, width);
        var spanning = new List<(int Last, int First, double Needed)>();
        var (reached, row) = (0.0, 0);
        foreach (var cell in drafts.Of(table, culture))
        {
            if (cell.Row > row)
            {
                for (; row < cell.Row; row++) reached += Settled(heights, spanning, row);
                if (reached > limit) break;
            }
            var needed = Needed(cell, widths.Skip(cell.Column).Take(cell.ColumnSpan).Sum(), culture);
            var last = Math.Min(count, cell.Row + Math.Max(1, cell.RowSpan)) - 1;
            spanning.Add((last, cell.Row, needed));
        }
        if (reached <= limit)
            for (; row < count; row++) Settled(heights, spanning, row);
        return heights;
    }

    private double Settled(double[] heights, List<(int Last, int First, double Needed)> spanning, int row)
    {
        foreach (var (_, first, needed) in spanning.Where(cell => cell.Last == row))
        {
            var missing = needed - heights[first..(row + 1)].Sum();
            if (missing > Tolerance) heights[row] = Math.Round(heights[row] + missing, 2);
        }
        spanning.RemoveAll(cell => cell.Last == row);
        return heights[row];
    }

    private double Needed(TableCellDraft cell, double width, CultureInfo culture)
    {
        if (cell.Turned || cell.Text.Paragraphs.All(paragraph => paragraph.Text.Length == 0)) return 0;
        var inner = box.Inner(new Rect(0, 0, width, Roomy), cell.Margins);
        var edges = cell.Loose ? 0 : Roomy - inner.Height;
        return lines.Of(cell, Brushes.Transparent, inner.Width, culture).Sum(line => line.Height) + edges;
    }
}

public interface ITableColumnWidths
{
    IReadOnlyList<double> Of(DataTableObject table, double available);
}

public sealed class TableColumnWidths : ITableColumnWidths
{
    private readonly OptimalColumnSizing _optimal = new(new ColumnWidths());

    public IReadOnlyList<double> Of(DataTableObject table, double available)
    {
        ArgumentNullException.ThrowIfNull(table);
        var fractions = table.Layout.ColumnFractions;
        if (fractions.Count != table.Snapshot.Columns.Count) fractions = _optimal.Apply(table).ColumnFractions;
        return [.. fractions.Select(fraction => fraction * available)];
    }
}
