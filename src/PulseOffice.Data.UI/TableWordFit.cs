using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Data.UI;

public interface ITableWordFit
{
    DataTableObject Widen(DataTableObject table, CultureInfo culture);
}

public sealed class TableWordFit(ITableCellDrafts drafts, ITableCellTextStyles styles, ITableCellBox box) : ITableWordFit
{
    private const double Probe = 1000;
    private const double Slack = 1;

    public DataTableObject Widen(DataTableObject table, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(culture);
        var columns = table.Snapshot.Columns.Count;
        if (columns == 0) return table;
        var total = table.NaturalSize.Width.Value / 20.0;
        var fractions = table.Layout.ColumnFractions.Count == columns
            ? table.Layout.ColumnFractions
            : [.. Enumerable.Repeat(1.0 / columns, columns)];
        var widths = fractions.Select(fraction => fraction * total).ToArray();
        var needed = new double[columns];
        foreach (var cell in drafts.Of(table, culture).Where(cell => cell.ColumnSpan == 1 && cell.Column < columns))
            needed[cell.Column] = Math.Max(needed[cell.Column], Longest(cell, culture) + Padding(cell));
        var widened = widths.Select((width, column) => Math.Max(width, needed[column])).ToArray();
        if (widened.SequenceEqual(widths)) return table;
        var sum = widened.Sum();
        return table with
        {
            Layout = table.Layout with { ColumnFractions = [.. widened.Select(width => width / sum)] },
            NaturalSize = new DocumentSize(new Twip((int)Math.Ceiling(sum * 20)), table.NaturalSize.Height),
        };
    }

    private double Longest(TableCellDraft cell, CultureInfo culture)
    {
        var face = styles.Typeface(cell.Look);
        if (cell.Header) face = new Typeface(face.FontFamily, face.Style, FontWeight.SemiBold);
        return cell.Text.PlainText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => new FormattedText(word, culture, ReadingDirection.Of(word), face, cell.Size, null).WidthIncludingTrailingWhitespace)
            .DefaultIfEmpty(0)
            .Max() + Slack;
    }

    private double Padding(TableCellDraft cell) =>
        Probe - box.Inner(new Rect(0, 0, Probe, Probe), cell.Margins).Width;
}
