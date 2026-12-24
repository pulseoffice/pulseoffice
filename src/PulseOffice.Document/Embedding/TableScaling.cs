namespace PulseOffice.Document.Embedding;

public interface ITableScaling
{
    DataTableObject Scaled(DataTableObject table, double factor);
}

public sealed class TableScaling : ITableScaling
{
    private const double SmallestFontSize = 1;

    public DataTableObject Scaled(DataTableObject table, double factor)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!double.IsFinite(factor) || factor <= 0 || factor == 1) return table;
        var rows = table.Snapshot.Rows.Count + (table.Style.HeaderRow ? 1 : 0);
        return table with
        {
            Style = table.Style with { FontSize = Size(table.Style.FontSize, factor) },
            Layout = table.Layout with { RowHeights = [.. Enumerable.Range(0, rows).Select(row => TableMetrics.RowHeight(table, row) * factor)] },
            CellFormats = [.. table.CellFormats.Select(format => format with
            {
                Look = format.Look is { FontSize: { } size } look ? look with { FontSize = Size(size, factor) } : format.Look,
                Margins = format.Margins is { } margins ? new TableCellMargins(margins.Left * factor, margins.Right * factor, margins.Top * factor, margins.Bottom * factor) : null,
            })],
            CellTexts = [.. table.CellTexts.Select(text => text with
            {
                Paragraphs = [.. text.Paragraphs.Select(paragraph => paragraph with
                {
                    Runs = [.. paragraph.Runs.Select(run => run.FontSize is { } size ? run with { FontSize = Size(size, factor) } : run)],
                })],
            })],
        };
    }

    private double Size(double size, double factor) => Math.Max(SmallestFontSize, Math.Round(size * factor * 2) / 2);
}
