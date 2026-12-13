using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;

namespace PulseOffice.Data.UI;

public sealed record DataTableInks(Color Paper, Color Text, Color Muted, Color? Header = null)
{
    public static readonly DataTableInks Document = new(Colors.White, Color.FromRgb(0x1E, 0x29, 0x3B), Color.FromRgb(0x64, 0x74, 0x8B));
}

public interface IDataTableRenderer
{
    void Render(DrawingContext context, DataTableObject table, Rect bounds, System.Globalization.CultureInfo culture);

    void Render(DrawingContext context, DataTableObject table, Rect bounds, System.Globalization.CultureInfo culture, DataTableInks inks) =>
        Render(context, table, bounds, culture);

    IReadOnlyList<double> ColumnWidths(DataSnapshot snapshot, double available, double fontSize);
}

public sealed class DataTableRenderer : IDataTableRenderer
{
    private readonly ITextCatalog _texts;
    private readonly ITableCellTextStyles _styles;
    private readonly ITableCellBox _box;
    private readonly ITableCellRichText _rich;
    private readonly OptimalColumnSizing _optimal = new(new PulseOffice.Document.Tables.ColumnWidths());

    public DataTableRenderer(ITextCatalog texts)
        : this(texts, new TableCellTextStyles(), new TableCellBox())
    {
    }

    public DataTableRenderer(ITextCatalog texts, ITableCellTextStyles styles, ITableCellBox box)
        : this(texts, styles, box, new TableCellRichText(styles))
    {
    }

    public DataTableRenderer(ITextCatalog texts, ITableCellTextStyles styles, ITableCellBox box, ITableCellRichText rich)
    {
        _texts = texts;
        _styles = styles;
        _box = box;
        _rich = rich;
    }

    private const double CellPadding = 6;
    private const double MinimumColumnWidth = 48;

    public void Render(DrawingContext context, DataTableObject table, Rect bounds, System.Globalization.CultureInfo culture) =>
        Render(context, table, bounds, culture, DataTableInks.Document);

    public void Render(DrawingContext context, DataTableObject table, Rect bounds, System.Globalization.CultureInfo culture, DataTableInks inks)
    {
        ArgumentNullException.ThrowIfNull(inks);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(culture);

        var snapshot = table.Snapshot;
        var style = table.Style;
        var typeface = new Typeface(FontFamily.Default);
        var text = new SolidColorBrush(inks.Text);
        var muted = new SolidColorBrush(inks.Muted);
        var line = new Pen(new SolidColorBrush(inks.Muted, 0.25), 1);
        var accent = inks.Header is { } header ? new SolidColorBrush(header)
            : style.AccentHex is { Length: > 0 } hex && Color.TryParse(hex, out var parsed)
            ? new SolidColorBrush(parsed)
            : new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));

        if (snapshot.Columns.Count == 0)
        {
            Draw(context, culture, table.LastError ?? _texts["data.table.empty"], muted, bounds.TopLeft + new Point(CellPadding, CellPadding),
                typeface, style.FontSize, bounds.Width);
            return;
        }

        var headerOffset = style.HeaderRow ? 1 : 0;
        var heights = Enumerable.Range(0, snapshot.Rows.Count + headerOffset)
            .Select(i => TableMetrics.RowHeight(table, i)).ToArray();
        if (style.OwnLook)
        {
            RenderOwnLook(context, culture, table, bounds, heights, typeface);
            return;
        }
        var rowHeight = style.HeaderRow ? heights[0] : style.FontSize * 1.9;
        var widths = Widths(table, bounds.Width);
        context.FillRectangle(new SolidColorBrush(inks.Paper), new Rect(bounds.X, bounds.Y, bounds.Width, Math.Min(bounds.Height, heights.Sum())));
        var y = bounds.Y;

        if (style.HeaderRow)
        {
            context.FillRectangle(
                new SolidColorBrush(accent.Color, 0.14), new Rect(bounds.X, y, bounds.Width, rowHeight));

            var x = bounds.X;
            var headerIndex = new TableCellIndex(table);
            for (var i = 0; i < snapshot.Columns.Count; i++)
            {
                var span = HeaderSpan(table, i);
                var headerRich = headerIndex.Text(TableCellFormat.HeaderRow, i, snapshot.Columns[i].Name);
                if (span > 0 && headerRich is not null)
                    CellText(context, culture, snapshot.Columns[i].Name, accent,
                        _box.Inner(new Rect(x, y, widths.Skip(i).Take(span).Sum(), rowHeight), null), typeface, style.FontSize,
                        TableCellLook.Plain with { Bold = true }, CellVerticalAlign.Center, CellTextDirection.Horizontal, headerRich);
                else if (span > 0)
                    Draw(context, culture, snapshot.Columns[i].Name, accent,
                        new Point(x + CellPadding, y + rowHeight * 0.2), typeface, style.FontSize,
                        widths.Skip(i).Take(span).Sum() - CellPadding * 2, bold: true);
                x += widths[i];
            }

            y += rowHeight;
        }

        var bodyTop = y;
        var xs = new double[snapshot.Columns.Count + 1];
        xs[0] = bounds.X;
        for (var c = 0; c < snapshot.Columns.Count; c++) xs[c + 1] = xs[c] + widths[c];
        var index = new TableCellIndex(table);

        var tops = new double[snapshot.Rows.Count + 1];
        tops[0] = bodyTop;
        for (var r = 0; r < snapshot.Rows.Count; r++) tops[r + 1] = tops[r] + heights[r + headerOffset];

        for (var r = 0; r < snapshot.Rows.Count; r++)
        {
            var rowTop = tops[r];
            var bodyRowHeight = heights[r + headerOffset];
            if (rowTop >= bounds.Bottom) break;

            if (style.BandedRows && r % 2 == 1)
                context.FillRectangle(
                    new SolidColorBrush(inks.Muted, 0.08),
                    new Rect(bounds.X, rowTop, bounds.Width, bodyRowHeight));

            var row = snapshot.Rows[r];

            for (var c = 0; c < snapshot.Columns.Count; c++)
            {
                if (index.Cover(r, c) is not null) continue;

                var origin = index.Origin(r, c);
                var colSpan = origin?.ColumnSpan ?? 1;
                var rowSpan = origin?.RowSpan ?? 1;

                var cellRight = xs[Math.Min(c + colSpan, snapshot.Columns.Count)];
                var cellBottom = tops[Math.Min(r + rowSpan, snapshot.Rows.Count)];

                var value = c < row.Count ? row[c] : null;
                var kind = snapshot.Columns[c].Kind;

                var cellHeight = cellBottom - rowTop;
                var textHeight = style.FontSize * 1.3;
                var valign = index.Format(r, c)?.VerticalAlign ?? CellVerticalAlign.Top;
                var textY = valign switch
                {
                    CellVerticalAlign.Center => rowTop + (cellHeight - textHeight) / 2,
                    CellVerticalAlign.Bottom => rowTop + cellHeight - textHeight - bodyRowHeight * 0.2,
                    _ => rowTop + Math.Max(0, (Math.Min(bodyRowHeight, style.FontSize * 1.9) - textHeight) / 2),
                };

                var shown = index.Shown(r, c, value) ?? Format(value, kind, culture);
                var rich = index.Text(r, c, index.Shown(r, c, value) ?? value?.ToString());
                if (index.Format(r, c) is { HasLayout: true } || rich is not null)
                {
                    var laidOut = index.Format(r, c);
                    CellText(context, culture, shown, text, _box.Inner(new Rect(new Point(xs[c], rowTop), new Point(cellRight, cellBottom)), laidOut?.Margins),
                        typeface, style.FontSize, TableCellLook.Plain with { Horizontal = kind == DataValueKind.Number ? CellHorizontalAlign.Right : null }, valign,
                        laidOut?.Direction ?? CellTextDirection.Horizontal, rich);
                }
                else
                    Draw(context, culture, shown, text,
                        new Point(xs[c] + CellPadding, textY), typeface, style.FontSize,
                        cellRight - xs[c] - CellPadding * 2,
                        alignRight: kind == DataValueKind.Number);

                if (style.Grid)
                    context.DrawRectangle(null, line, new Rect(
                        new Point(xs[c], rowTop), new Point(cellRight, Math.Min(cellBottom, bounds.Bottom))));
            }
        }

        if (style.Grid && style.HeaderRow)
        {
            var hx = bounds.X;
            for (var i = 0; i < widths.Count; i++)
            {
                var span = HeaderSpan(table, i);
                if (span > 0) context.DrawRectangle(null, line, new Rect(hx, bounds.Y, widths.Skip(i).Take(span).Sum(), rowHeight));
                hx += widths[i];
            }
        }
    }

    private int HeaderSpan(DataTableObject table, int column) =>
        table.Merges.Any(merge => merge.Covers(TableCellFormat.HeaderRow, column))
            ? 0
            : table.Merges.FirstOrDefault(merge => merge.IsOrigin(TableCellFormat.HeaderRow, column))?.ColumnSpan ?? 1;

    private void RenderOwnLook(DrawingContext context, System.Globalization.CultureInfo culture, DataTableObject table, Rect bounds, double[] heights, Typeface typeface)
    {
        var snapshot = table.Snapshot;
        var columns = snapshot.Columns.Count;
        var widths = Widths(table, bounds.Width);
        var xs = new double[columns + 1];
        xs[0] = bounds.X;
        for (var c = 0; c < columns; c++) xs[c + 1] = xs[c] + widths[c];

        var first = table.Style.HeaderRow ? TableCellFormat.HeaderRow : 0;
        var displayedRows = snapshot.Rows.Count - first;
        var tops = new double[displayedRows + 1];
        tops[0] = bounds.Y;
        for (var d = 0; d < displayedRows; d++) tops[d + 1] = tops[d] + heights[Math.Min(d, heights.Length - 1)];

        var index = new TableCellIndex(table);
        var cells = new List<(Rect Area, TableCellFormat? Format, string Text, DataValueKind Kind, TableCellText? Rich)>();
        for (var row = first; row < snapshot.Rows.Count; row++)
        {
            var top = tops[row - first];
            if (top >= bounds.Bottom) break;
            for (var c = 0; c < columns; c++)
            {
                if (index.Cover(row, c) is not null) continue;
                var origin = index.Origin(row, c);
                var displayed = row - first;
                var right = xs[Math.Min(c + (origin?.ColumnSpan ?? 1), columns)];
                var bottom = tops[Math.Min(displayed + (origin?.RowSpan ?? 1), displayedRows)];
                var value = row >= 0 && c < snapshot.Rows[row].Count ? snapshot.Rows[row][c] : null;
                var shown = row < 0 ? null : index.Shown(row, c, value);
                var text = row < 0 ? snapshot.Columns[c].Name : shown ?? (c < snapshot.Rows[row].Count ? Format(value, snapshot.Columns[c].Kind, culture) : string.Empty);
                var raw = row < 0 ? snapshot.Columns[c].Name : shown ?? value?.ToString();
                cells.Add((new Rect(new Point(xs[c], tops[displayed]), new Point(right, bottom)),
                    index.Format(row, c), text, snapshot.Columns[c].Kind, index.Text(row, c, raw)));
            }
        }

        foreach (var cell in cells)
            context.FillRectangle(cell.Format?.Look?.FillHex is { } fill && Color.TryParse(fill, out var colour) ? new SolidColorBrush(colour) : Brushes.White, cell.Area);

        foreach (var cell in cells)
        {
            var look = cell.Format?.Look ?? TableCellLook.Plain;
            var size = look.FontSize ?? table.Style.FontSize;
            var brush = new SolidColorBrush(look.TextHex is { } hex && Color.TryParse(hex, out var ink) ? ink : Colors.Black);
            CellText(context, culture, cell.Text, brush, _box.Inner(cell.Area, cell.Format?.Margins), _styles.Typeface(look), size, look,
                cell.Format?.VerticalAlign ?? CellVerticalAlign.Top, cell.Format?.Direction ?? CellTextDirection.Horizontal, cell.Rich);
        }

        foreach (var cell in cells)
        {
            var look = cell.Format?.Look ?? TableCellLook.Plain;
            Border(context, look.Top, cell.Area.TopLeft, cell.Area.TopRight);
            Border(context, look.Bottom, cell.Area.BottomLeft, cell.Area.BottomRight);
            Border(context, look.Left, cell.Area.TopLeft, cell.Area.BottomLeft);
            Border(context, look.Right, cell.Area.TopRight, cell.Area.BottomRight);
        }
    }

    private void CellText(DrawingContext context, System.Globalization.CultureInfo culture, string content, IBrush brush, Rect inner, Typeface typeface,
        double size, TableCellLook look, CellVerticalAlign valign, CellTextDirection direction, TableCellText? rich = null)
    {
        if (content.Length == 0) return;
        if (rich is not null && direction == CellTextDirection.Stacked)
        {
            RichCellText(context, culture, rich.Stacked(), brush, inner, size, look with { Horizontal = CellHorizontalAlign.Center }, valign, CellTextDirection.Horizontal);
            return;
        }
        if (rich is not null)
        {
            RichCellText(context, culture, rich, brush, inner, size, look, valign, direction);
            return;
        }
        if (look.Horizontal is CellHorizontalAlign.Justify && direction != CellTextDirection.Stacked)
        {
            var paragraphs = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
                .Select(paragraph => new TableCellParagraph([new TableTextRun(paragraph)]));
            RichCellText(context, culture, new TableCellText(0, 0, [.. paragraphs]), brush, inner, size, look, valign, direction);
            return;
        }
        if (direction == CellTextDirection.Stacked)
        {
            var characters = new List<string>();
            var elements = System.Globalization.StringInfo.GetTextElementEnumerator(content);
            while (elements.MoveNext()) characters.Add(elements.GetTextElement());
            var stacked = string.Join('\n', characters);
            var column = new FormattedText(stacked, culture, FlowDirection.LeftToRight, typeface, size, brush) { MaxTextWidth = Math.Max(1, inner.Width), TextAlignment = TextAlignment.Center };
            if (_styles.Decorations(look) is { } decorations) column.SetTextDecorations(decorations);
            context.DrawText(column, new Point(inner.X, Aligned(inner.Y, inner.Height, column.Height, valign)));
            return;
        }
        var turned = direction is CellTextDirection.Down or CellTextDirection.Up;
        var (lineWidth, lineSpan) = turned ? (inner.Height, inner.Width) : (inner.Width, inner.Height);
        var textHeight = size * 1.3;
        var offset = Aligned(0, lineSpan, textHeight, valign);
        using var frame = turned
            ? context.PushTransform(direction == CellTextDirection.Down
                ? Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateTranslation(inner.Right, inner.Top)
                : Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(inner.Left, inner.Bottom))
            : context.PushTransform(Matrix.CreateTranslation(inner.X, inner.Y));
        Draw(context, culture, content, brush, new Point(0, offset), typeface, size, lineWidth,
            alignRight: look.Horizontal is CellHorizontalAlign.Right, centre: look.Horizontal is CellHorizontalAlign.Center,
            decorations: _styles.Decorations(look));
    }

    private void RichCellText(DrawingContext context, System.Globalization.CultureInfo culture, TableCellText rich, IBrush brush, Rect inner,
        double size, TableCellLook look, CellVerticalAlign valign, CellTextDirection direction)
    {
        var turned = direction is CellTextDirection.Down or CellTextDirection.Up;
        var (lineWidth, lineSpan) = turned ? (inner.Height, inner.Width) : (inner.Width, inner.Height);
        var lines = _rich.Lines(rich, look, size, brush, lineWidth, culture);
        var offset = Aligned(0, lineSpan, lines.Sum(line => line.Height), valign);
        using var frame = turned
            ? context.PushTransform(direction == CellTextDirection.Down
                ? Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateTranslation(inner.Right, inner.Top)
                : Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(inner.Left, inner.Bottom))
            : context.PushTransform(Matrix.CreateTranslation(inner.X, inner.Y));
        using var clip = context.PushClip(new Rect(0, 0, Math.Max(0, lineWidth), Math.Max(0, lineSpan)));
        _rich.Draw(context, lines, new Point(0, offset));
    }

    private static double Aligned(double start, double span, double extent, CellVerticalAlign valign) => valign switch
    {
        CellVerticalAlign.Center => start + (span - extent) / 2,
        CellVerticalAlign.Bottom => start + span - extent,
        _ => start,
    };

    private void Border(DrawingContext context, TableBorderLine? line, Point from, Point to)
    {
        if (line is not { WidthPoints: > 0 } || !Color.TryParse(line.ColorHex, out var colour)) return;
        context.DrawLine(new Pen(new SolidColorBrush(colour), line.WidthPoints), from, to);
    }

    private IReadOnlyList<double> Widths(DataTableObject table, double available)
    {
        var fractions = table.Layout.ColumnFractions;
        if (fractions.Count != table.Snapshot.Columns.Count) fractions = _optimal.Apply(table).ColumnFractions;
        return [.. fractions.Select(fraction => fraction * available)];
    }

    public IReadOnlyList<double> ColumnWidths(DataSnapshot snapshot, double available, double fontSize)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.Columns.Count == 0) return [];

        var weights = new double[snapshot.Columns.Count];

        for (var c = 0; c < snapshot.Columns.Count; c++)
        {
            var longest = (double)snapshot.Columns[c].Name.Length;

            foreach (var row in snapshot.Rows.Take(50))
                if (c < row.Count)
                    longest = Math.Max(longest, Format(row[c], snapshot.Columns[c].Kind, System.Globalization.CultureInfo.InvariantCulture).Length);

            weights[c] = Math.Max(MinimumColumnWidth, Math.Min(longest, 40) * fontSize * 0.58 + CellPadding * 2);
        }

        var total = weights.Sum();
        if (total <= 0) return weights;

        var scale = available / total;
        return [.. weights.Select(width => width * scale)];
    }

    private static string Format(object? value, DataValueKind kind, System.Globalization.CultureInfo culture) => value switch
    {
        null or DBNull => string.Empty,
        DateTime moment => kind == DataValueKind.Date && moment.TimeOfDay == TimeSpan.Zero
            ? moment.ToString("d", culture)
            : moment.ToString("g", culture),
        bool flag => flag.ToString(culture),
        IFormattable number when kind == DataValueKind.Number =>
            number.ToString("0.########", culture),
        _ => value.ToString() ?? string.Empty,
    };

    private static void Draw(
        DrawingContext context, System.Globalization.CultureInfo culture, string content, IBrush brush, Point origin, Typeface typeface,
        double size, double width, bool bold = false, bool alignRight = false, bool centre = false, TextDecorationCollection? decorations = null)
    {
        if (content.Length == 0) return;

        var formatted = new FormattedText(
            content, culture, FlowDirection.LeftToRight,
            bold ? new Typeface(typeface.FontFamily, weight: FontWeight.SemiBold) : typeface,
            size, brush)
        {
            MaxTextWidth = Math.Max(1, width),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        if (decorations is not null) formatted.SetTextDecorations(decorations);

        var x = alignRight ? origin.X + Math.Max(0, width - formatted.Width)
            : centre ? origin.X + Math.Max(0, (width - formatted.Width) / 2)
            : origin.X;
        context.DrawText(formatted, new Point(x, origin.Y));
    }
}
