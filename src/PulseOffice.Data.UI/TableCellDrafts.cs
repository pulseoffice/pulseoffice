using System.Globalization;
using Avalonia.Media;
using PulseOffice.Document.Embedding;

namespace PulseOffice.Data.UI;

public sealed record TableCellDraft(int Row, int Column, int RowSpan, int ColumnSpan, TableCellText Text, TableCellLook Look, double Size)
{
    public bool Header { get; init; }

    public bool Loose { get; init; }

    public string? FillHex { get; init; }

    public TableCellMargins? Margins { get; init; }

    public CellVerticalAlign Vertical { get; init; } = CellVerticalAlign.Top;

    public CellTextDirection Direction { get; init; } = CellTextDirection.Horizontal;

    public bool Turned => Direction is CellTextDirection.Down or CellTextDirection.Up;
}

public interface ITableCellDrafts
{
    IEnumerable<TableCellDraft> Of(DataTableObject table, CultureInfo culture);

    string Shown(object? value, DataValueKind kind, CultureInfo culture);
}

public interface ITableNumberText
{
    string Shown(double value, string formatCode, CultureInfo culture);
}

public sealed class SheetTableNumberText(PulseOffice.Sheets.Formatting.INumberFormatParser parser) : ITableNumberText
{
    private readonly PulseOffice.Sheets.Formatting.INumberFormatParser _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    private readonly System.Collections.Concurrent.ConcurrentDictionary<CultureInfo, PulseOffice.Sheets.Formatting.NumberFormatter> _formatters = new();

    public string Shown(double value, string formatCode, CultureInfo culture) =>
        _formatters.GetOrAdd(culture, key => new PulseOffice.Sheets.Formatting.NumberFormatter(key, DateTime.FromOADate))
            .Format(PulseOffice.Sheets.Values.CellValue.Number(value), _parser.Parse(formatCode)).Text;

    public SheetTableNumberText() : this(new PulseOffice.Sheets.Formatting.NumberFormatParser()) { }
}

public sealed class TableCellDrafts(ITableNumberText numbers, IDataValueText values) : ITableCellDrafts
{
    private readonly ITableNumberText _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public TableCellDrafts() : this(new SheetTableNumberText(), new DataValueText()) { }

    public TableCellDrafts(ITableNumberText numbers) : this(numbers, new DataValueText()) { }

    public IEnumerable<TableCellDraft> Of(DataTableObject table, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(table);
        var snapshot = table.Snapshot;
        var index = new TableCellIndex(table);
        var offset = table.Style.HeaderRow ? 1 : 0;
        for (var row = -offset; row < snapshot.Rows.Count; row++)
            for (var column = 0; column < snapshot.Columns.Count; column++)
            {
                if (index.Cover(row, column) is not null) continue;
                yield return Draft(table, index, row, column, offset, culture);
            }
    }

    public string Shown(object? value, DataValueKind kind, CultureInfo culture) => value switch
    {
        null or DBNull => string.Empty,
        DateTime moment => kind == DataValueKind.Date && moment.TimeOfDay == TimeSpan.Zero
            ? moment.ToString("d", culture)
            : moment.ToString("g", culture),
        bool flag => flag.ToString(culture),
        IFormattable number when kind == DataValueKind.Number =>
            number.ToString("0.########", culture),
        _ => values.Of(value),
    };

    private TableCellDraft Draft(DataTableObject table, TableCellIndex index, int row, int column, int offset, CultureInfo culture)
    {
        var snapshot = table.Snapshot;
        var kind = snapshot.Columns[column].Kind;
        var header = row < 0;
        var value = !header && column < snapshot.Rows[row].Count ? snapshot.Rows[row][column] : null;
        var numbered = header ? null : index.Shown(row, column, value) ?? Reformatted(index, row, column, value, culture);
        var plain = header ? snapshot.Columns[column].Name : numbered ?? Shown(value, kind, culture);
        var raw = header ? snapshot.Columns[column].Name : numbered ?? (value is null or DBNull ? null : values.Of(value));
        var rich = index.Text(row, column, raw);
        var format = index.Format(row, column);
        var origin = index.Origin(row, column);
        var own = table.Style.OwnLook;
        var look = own ? format?.Look ?? TableCellLook.Plain
            : header ? TableCellLook.Plain with { Bold = true }
            : TableCellLook.Plain with { Horizontal = kind == DataValueKind.Number ? CellHorizontalAlign.Right : null };
        return new TableCellDraft(row + offset, column, origin?.RowSpan ?? 1, origin?.ColumnSpan ?? 1, rich ?? Plain(row, column, plain), look,
            own ? look.FontSize ?? table.Style.FontSize : table.Style.FontSize)
        {
            Header = header,
            Loose = !own && rich is null && (header || format is not { HasLayout: true }),
            FillHex = format?.Look?.FillHex,
            Margins = own || !header ? format?.Margins : null,
            Vertical = !own && header ? CellVerticalAlign.Center : format?.VerticalAlign ?? CellVerticalAlign.Top,
            Direction = !own && header ? CellTextDirection.Horizontal : format?.Direction ?? CellTextDirection.Horizontal,
        };
    }

    private string? Reformatted(TableCellIndex index, int row, int column, object? value, CultureInfo culture) =>
        index.FormatCode(row, column) is { Length: > 0 } code && value is double or float or decimal or int or long or short or byte
            ? _numbers.Shown(Convert.ToDouble(value, CultureInfo.InvariantCulture), code, culture)
            : null;

    private TableCellText Plain(int row, int column, string content) =>
        new(row, column, [.. content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(paragraph => new TableCellParagraph([new TableTextRun(paragraph)]))]);
}

public interface ITableCellLines
{
    IReadOnlyList<FormattedText> Of(TableCellDraft cell, IBrush brush, double width, CultureInfo culture);
}

public sealed class TableCellLines(ITableCellRichText rich) : ITableCellLines
{
    public IReadOnlyList<FormattedText> Of(TableCellDraft cell, IBrush brush, double width, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var stacked = cell.Direction == CellTextDirection.Stacked;
        return rich.Lines(stacked ? cell.Text.Stacked() : cell.Text, stacked ? cell.Look with { Horizontal = CellHorizontalAlign.Center } : cell.Look,
            cell.Size, brush, width, culture);
    }
}
