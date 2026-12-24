namespace PulseOffice.Document.Embedding;

public interface ITableTextExtent
{
    double Width(string text, double size, bool bold);

    double LineHeight(double size);
}

public sealed class EstimatedTableTextExtent : ITableTextExtent
{
    private const double Advance = 0.55;
    private const double SpaceAdvance = 0.28;
    private const double BoldFactor = 1.08;
    private const double LineFactor = 1.2;

    public double Width(string text, double size, bool bold) =>
        text.Sum(character => character == ' ' ? SpaceAdvance : Advance) * size * (bold ? BoldFactor : 1);

    public double LineHeight(double size) => size * LineFactor;
}

public interface ITableRowMeasure
{
    IReadOnlyList<double> Heights(DataTableObject table, double width, double emptyFactor);
}

public sealed class TableRowMeasure(ITableTextExtent extent) : ITableRowMeasure
{
    private const double DefaultSide = 7.2;
    private const double DefaultEdge = 3.6;

    private readonly TableGeometry _geometry = new();

    public IReadOnlyList<double> Heights(DataTableObject table, double width, double emptyFactor)
    {
        ArgumentNullException.ThrowIfNull(table);
        var snapshot = table.Snapshot;
        var columns = snapshot.Columns.Count;
        var first = table.Style.HeaderRow ? TableCellFormat.HeaderRow : 0;
        var fractions = _geometry.ColumnShares(table);
        var index = new TableCellIndex(table);
        var heights = new List<double>();
        for (var row = first; row < snapshot.Rows.Count; row++)
        {
            var least = table.Style.FontSize * emptyFactor;
            var tallest = least;
            for (var column = 0; column < columns; column++)
            {
                if (index.Cover(row, column) is not null) continue;
                var origin = index.Origin(row, column);
                if (origin is { RowSpan: > 1 }) continue;
                var span = origin?.ColumnSpan ?? 1;
                var cellWidth = double.IsFinite(width) ? width * fractions.Skip(column).Take(span).Sum() : double.PositiveInfinity;
                tallest = Math.Max(tallest, Height(table, index, row, column, cellWidth, least));
            }
            heights.Add(tallest);
        }
        return heights;
    }

    private double Height(DataTableObject table, TableCellIndex index, int row, int column, double width, double least)
    {
        var value = row < 0 ? table.Snapshot.Columns[column].Name : column < table.Snapshot.Rows[row].Count ? table.Snapshot.Rows[row][column] : null;
        var plain = index.Shown(row, column, value) ?? Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
        var format = index.Format(row, column);
        var baseSize = format?.Look?.FontSize ?? table.Style.FontSize;
        var bold = format?.Look?.Bold ?? row < 0;
        var paragraphs = index.Text(row, column, plain)?.Paragraphs
            .Select(paragraph => (paragraph.Text, Size: paragraph.Runs.Select(run => run.FontSize ?? baseSize).DefaultIfEmpty(baseSize).Max(),
                Bold: paragraph.Runs.Any(run => run.Bold ?? bold)))
            .ToList()
            ?? [.. plain.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(text => (text, Size: baseSize, Bold: bold))];
        if (paragraphs.All(paragraph => paragraph.Text.Length == 0)) return least;
        var margins = format?.Margins ?? new TableCellMargins(DefaultSide, DefaultSide, DefaultEdge, DefaultEdge);
        var direction = format?.Direction ?? CellTextDirection.Horizontal;
        return direction switch
        {
            CellTextDirection.Down or CellTextDirection.Up =>
                paragraphs.Max(paragraph => extent.Width(paragraph.Text, paragraph.Size, paragraph.Bold)) + margins.Left + margins.Right,
            CellTextDirection.Stacked =>
                paragraphs.Max(paragraph => paragraph.Text.Length * extent.LineHeight(paragraph.Size)) + margins.Top + margins.Bottom,
            _ => paragraphs.Sum(paragraph => Lines(paragraph.Text, paragraph.Size, paragraph.Bold, width - margins.Left - margins.Right) * extent.LineHeight(paragraph.Size))
                + margins.Top + margins.Bottom,
        };
    }

    private int Lines(string text, double size, bool bold, double room)
    {
        if (!double.IsFinite(room)) return 1;
        if (room <= 0) return Math.Max(1, text.Length);
        var lines = 1;
        var used = 0.0;
        var space = extent.Width(" ", size, bold);
        foreach (var word in text.Split(' '))
        {
            var length = extent.Width(word, size, bold);
            var needed = used == 0 ? length : used + space + length;
            if (needed <= room) used = needed;
            else if (used == 0)
            {
                lines += (int)Math.Ceiling(length / room) - 1;
                used = length % room;
            }
            else
            {
                lines++;
                used = length;
                if (length > room)
                {
                    lines += (int)Math.Ceiling(length / room) - 1;
                    used = length % room;
                }
            }
        }
        return lines;
    }
}
