using PulseOffice.UI.Theming;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;

namespace PulseOffice.Data.UI;

public sealed record DataTableInks(Color Paper, Color Text, Color Muted, Color? Header = null)
{
    public bool OneLineRows { get; init; }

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
    private readonly ITableCellBox _box;
    private readonly ITableCellDrafts _drafts;
    private readonly ITableColumnWidths _columns;
    private readonly ITableCellRichText _rich;
    private readonly ITableCellLines _lines;
    private readonly ITableRowFit _fit;

    public DataTableRenderer(ITextCatalog texts)
        : this(texts, new TableCellTextStyles(), new TableCellBox())
    {
    }

    public DataTableRenderer(ITextCatalog texts, ITableCellTextStyles styles, ITableCellBox box)
        : this(texts, styles, box, new TableCellRichText(styles))
    {
    }

    public DataTableRenderer(ITextCatalog texts, ITableCellTextStyles styles, ITableCellBox box, ITableCellRichText rich)
        : this(texts, styles, box, rich, new TableCellDrafts(), new TableColumnWidths())
    {
    }

    public DataTableRenderer(ITextCatalog texts, ITableCellTextStyles styles, ITableCellBox box, ITableCellRichText rich, ITableCellDrafts drafts, ITableColumnWidths columns)
    {
        _texts = texts;
        _drafts = drafts;
        _columns = columns;
        _box = box;
        _rich = rich;
        _lines = new TableCellLines(rich);
        _fit = new TableRowFit(_drafts, new TableCellLines(new TableCellRichText(styles)), box, _columns);
    }

    private const double CellPadding = 6;
    private const double MinimumColumnWidth = 48;
    private const double LooseTop = 0.3;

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

        var heights = inks.OneLineRows
            ? [.. Enumerable.Range(0, snapshot.Rows.Count + (style.HeaderRow ? 1 : 0)).Select(row => TableMetrics.RowHeight(table, row))]
            : _fit.Heights(table, bounds.Width, culture, bounds.Height);
        var xs = Edges(bounds.X, _columns.Of(table, bounds.Width));
        var tops = Edges(bounds.Y, heights);
        var cells = _drafts.Of(table, culture).TakeWhile(cell => tops[cell.Row] < bounds.Bottom)
            .Select(cell => (Cell: cell, Area: new Rect(
                new Point(xs[cell.Column], tops[cell.Row]),
                new Point(xs[Math.Min(cell.Column + cell.ColumnSpan, xs.Length - 1)], tops[Math.Min(cell.Row + cell.RowSpan, tops.Length - 1)]))))
            .ToList();

        if (style.OwnLook)
        {
            RenderOwnLook(context, culture, cells);
            return;
        }

        context.FillRectangle(new SolidColorBrush(inks.Paper), new Rect(bounds.X, bounds.Y, bounds.Width, Math.Min(bounds.Height, heights.Sum())));
        if (style.HeaderRow) context.FillRectangle(new SolidColorBrush(accent.Color, 0.14), new Rect(bounds.X, bounds.Y, bounds.Width, heights[0]));
        if (style.BandedRows)
            for (var row = style.HeaderRow ? 2 : 1; row < heights.Count && tops[row] < bounds.Bottom; row += 2)
                context.FillRectangle(new SolidColorBrush(inks.Muted, 0.08), new Rect(bounds.X, tops[row], bounds.Width, heights[row]));

        foreach (var (cell, area) in cells)
        {
            if (inks.OneLineRows) OneLine(context, culture, cell, cell.Header ? accent : text, area, typeface);
            else CellText(context, culture, cell, cell.Header ? accent : text, area);
            if (style.Grid) context.DrawRectangle(null, line, new Rect(area.TopLeft, new Point(area.Right, Math.Min(area.Bottom, bounds.Bottom))));
        }
    }

    private double[] Edges(double start, IReadOnlyList<double> sizes)
    {
        var edges = new double[sizes.Count + 1];
        edges[0] = start;
        for (var index = 0; index < sizes.Count; index++) edges[index + 1] = edges[index] + sizes[index];
        return edges;
    }

    private void RenderOwnLook(DrawingContext context, System.Globalization.CultureInfo culture, IReadOnlyList<(TableCellDraft Cell, Rect Area)> cells)
    {
        foreach (var (cell, area) in cells)
            context.FillRectangle(cell.FillHex is { } fill && Color.TryParse(fill, out var colour) ? new SolidColorBrush(colour) : Brushes.White, area);

        foreach (var (cell, area) in cells)
            CellText(context, culture, cell, new SolidColorBrush(cell.Look.TextHex is { } hex && Color.TryParse(hex, out var ink) ? ink : Colors.Black), area);

        foreach (var (cell, area) in cells)
        {
            Border(context, cell.Look.Top, area.TopLeft, area.TopRight);
            Border(context, cell.Look.Bottom, area.BottomLeft, area.BottomRight);
            Border(context, cell.Look.Left, area.TopLeft, area.BottomLeft);
            Border(context, cell.Look.Right, area.TopRight, area.BottomRight);
        }
    }

    private void OneLine(DrawingContext context, System.Globalization.CultureInfo culture, TableCellDraft cell, IBrush brush, Rect area, Typeface typeface) =>
        Draw(context, culture, cell.Text.PlainText.ReplaceLineEndings(" "), brush, new Point(area.X + CellPadding, area.Y + cell.Size * LooseTop), typeface, cell.Size,
            area.Width - CellPadding * 2, cell.Header, cell.Look.Horizontal is CellHorizontalAlign.Right);

    private void CellText(DrawingContext context, System.Globalization.CultureInfo culture, TableCellDraft cell, IBrush brush, Rect area)
    {
        if (cell.Text.Paragraphs.All(paragraph => paragraph.Text.Length == 0)) return;
        var inner = cell.Loose ? new Rect(area.X + CellPadding, area.Y, Math.Max(1, area.Width - CellPadding * 2), area.Height) : _box.Inner(area, cell.Margins);
        var (lineWidth, lineSpan) = cell.Turned ? (inner.Height, inner.Width) : (inner.Width, inner.Height);
        var lines = _lines.Of(cell, brush, lineWidth, culture);
        var extent = lines.Sum(line => line.Height);
        var offset = Aligned(0, lineSpan, extent, cell.Vertical);
        if (cell.Loose && cell.Vertical is CellVerticalAlign.Top) offset = Math.Min(cell.Size * LooseTop, Math.Max(0, (lineSpan - extent) / 2));
        if (cell.Loose && cell.Vertical is CellVerticalAlign.Bottom) offset -= Math.Min(cell.Size * LooseTop, Math.Max(0, (lineSpan - extent) / 2));
        using var frame = cell.Turned
            ? context.PushTransform(cell.Direction == CellTextDirection.Down
                ? Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateTranslation(inner.Right, inner.Top)
                : Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(inner.Left, inner.Bottom))
            : context.PushTransform(Matrix.CreateTranslation(inner.X, inner.Y));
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
                    longest = Math.Max(longest, _drafts.Shown(row[c], snapshot.Columns[c].Kind, System.Globalization.CultureInfo.InvariantCulture).Length);

            weights[c] = Math.Max(MinimumColumnWidth, Math.Min(longest, 40) * fontSize * 0.58 + CellPadding * 2);
        }

        var total = weights.Sum();
        if (total <= 0) return weights;

        var scale = available / total;
        return [.. weights.Select(width => width * scale)];
    }

    private static void Draw(
        DrawingContext context, System.Globalization.CultureInfo culture, string content, IBrush brush, Point origin, Typeface typeface,
        double size, double width, bool bold = false, bool alignRight = false, bool centre = false, TextDecorationCollection? decorations = null)
    {
        if (content.Length == 0) return;

        var formatted = new FormattedText(
            content, culture, ReadingDirection.Of(content),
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
