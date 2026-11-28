using System.Text.Json;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;

namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckTableEditing
{
    Func<DataTableObject, DataTableObject> SetTableCell(double row, double column, string text);

    Func<DataTableObject, DataTableObject> InsertTableRows(double row, double count);

    Func<DataTableObject, DataTableObject> DeleteTableRows(double row, double count);

    Func<DataTableObject, DataTableObject> InsertTableColumns(double column, double count);

    Func<DataTableObject, DataTableObject> DeleteTableColumns(double column, double count);

    Func<DataTableObject, DataTableObject> MergeTableCells(double row, double column, double lastRow, double lastColumn);

    Func<DataTableObject, DataTableObject> SplitTableCell(double row, double column);

    Func<DataTableObject, DataTableObject> SetTableCellRuns(double row, double column, string runs);

    Func<DataTableObject, DataTableObject> SetTableCellFill(double row, double column, double lastRow, double lastColumn, string hex);

    Func<DataTableObject, DataTableObject> SetTableCellBorders(double row, double column, double lastRow, double lastColumn, string hex, double widthPt);

    Func<DataTableObject, DataTableObject> SetTableCellMargins(double row, double column, double lastRow, double lastColumn, double leftPt, double rightPt, double topPt, double bottomPt);

    Func<DataTableObject, DataTableObject> SetTableCellDirection(double row, double column, double lastRow, double lastColumn, string direction);

    Func<DataTableObject, DataTableObject> SetTableStyle(string style);

    Func<DataTableObject, DataTableObject> SetTableBanding(bool headerRow, bool bandedRows, bool bandedColumns, bool firstColumn, bool lastColumn, bool totalRow);
}

public sealed class DeckTableEditing(
    IDeckScriptArguments arguments,
    PulseOffice.Exchange.Description.IContentDescriber describer,
    ITableStructure structure,
    IDeckTableLooks looks,
    IDeckTableStyleOptions styleOptions,
    ITableStylePresets presets) : IDeckTableEditing
{
    private const int MostTableLines = 100;

    public Func<DataTableObject, DataTableObject> SetTableCell(double row, double column, string text) => table =>
    {
        var description = describer.Object(table);
        var rows = (int)description["rows"]!;
        var columns = (int)description["columns"]!;
        var header = table.Style.HeaderRow ? 1 : 0;
        var r = arguments.Whole(row, nameof(row), rows) - 1 - header;
        var c = arguments.Whole(column, nameof(column), columns) - 1;
        return table with
        {
            Snapshot = Filled(table.Snapshot, rows - header, columns, r, c, text ?? string.Empty),
            CellTexts = [.. table.CellTexts.Where(cell => cell.Row != r || cell.Column != c)],
        };
    };

    public Func<DataTableObject, DataTableObject> InsertTableRows(double row, double count)
    {
        var added = arguments.Whole(count, nameof(count), MostTableLines);
        return table =>
        {
            var at = DataRow(table, arguments.Whole(row, nameof(row), Rows(table) + 1));
            for (var index = 0; index < added; index++) table = structure.InsertRow(table, at);
            return table;
        };
    }

    public Func<DataTableObject, DataTableObject> DeleteTableRows(double row, double count)
    {
        var removed = arguments.Whole(count, nameof(count), MostTableLines);
        return table =>
        {
            var first = DataRow(table, arguments.Whole(row, nameof(row), Rows(table)));
            var last = first + removed - 1;
            if (last >= table.Snapshot.Rows.Count || removed >= table.Snapshot.Rows.Count)
                throw new ArgumentOutOfRangeException(nameof(count), $"Only {table.Snapshot.Rows.Count} body rows exist and at least one must stay.");
            return structure.DeleteRows(table, first, last);
        };
    }

    public Func<DataTableObject, DataTableObject> InsertTableColumns(double column, double count)
    {
        var added = arguments.Whole(count, nameof(count), MostTableLines);
        return table =>
        {
            var at = arguments.Whole(column, nameof(column), table.Snapshot.Columns.Count + 1) - 1;
            for (var index = 0; index < added; index++)
                table = structure.InsertColumn(table, at, new DataColumn(string.Empty, DataValueKind.Text));
            return table;
        };
    }

    public Func<DataTableObject, DataTableObject> DeleteTableColumns(double column, double count)
    {
        var removed = arguments.Whole(count, nameof(count), MostTableLines);
        return table =>
        {
            var first = arguments.Whole(column, nameof(column), table.Snapshot.Columns.Count) - 1;
            var last = first + removed - 1;
            if (last >= table.Snapshot.Columns.Count || removed >= table.Snapshot.Columns.Count)
                throw new ArgumentOutOfRangeException(nameof(count), $"Only {table.Snapshot.Columns.Count} columns exist and at least one must stay.");
            return structure.DeleteColumns(table, first, last);
        };
    }

    public Func<DataTableObject, DataTableObject> MergeTableCells(double row, double column, double lastRow, double lastColumn) =>
        table =>
        {
            var range = Cells(table, row, column, lastRow, lastColumn);
            if (range.Top == range.Bottom && range.Left == range.Right)
                throw new ArgumentException("A merge needs at least two cells.", nameof(lastColumn));
            var merges = table.Merges.Where(merge => !Overlaps(merge, range)).ToList();
            merges.Add(new TableMerge(range.Top, range.Left, range.Bottom - range.Top + 1, range.Right - range.Left + 1));
            return table with { Merges = merges };
        };

    public Func<DataTableObject, DataTableObject> SplitTableCell(double row, double column) =>
        table =>
        {
            var range = Cells(table, row, column, row, column);
            var kept = table.Merges.Where(merge => !Overlaps(merge, range)).ToList();
            if (kept.Count == table.Merges.Count)
                throw new ArgumentException($"Cell {arguments.Number(row)},{arguments.Number(column)} is not merged.", nameof(row));
            return table with { Merges = kept };
        };

    public Func<DataTableObject, DataTableObject> SetTableCellRuns(double row, double column, string runs)
    {
        var parsed = Runs(runs);
        return table =>
        {
            var r = DataRow(table, arguments.Whole(row, nameof(row), Rows(table)));
            var c = arguments.Whole(column, nameof(column), table.Snapshot.Columns.Count) - 1;
            var text = new TableCellText(r, c, Paragraphs(parsed));
            return table with
            {
                Snapshot = Filled(table.Snapshot, table.Snapshot.Rows.Count, table.Snapshot.Columns.Count, r, c, text.PlainText),
                CellTexts = [.. table.CellTexts.Where(cell => cell.Row != r || cell.Column != c), text],
            };
        };
    }

    public Func<DataTableObject, DataTableObject> SetTableCellFill(double row, double column, double lastRow, double lastColumn, string hex)
    {
        var fill = arguments.Colour(hex, nameof(hex)) is { } rgb ? $"#{rgb:X6}" : null;
        return EditCells(row, column, lastRow, lastColumn, format => format with { Look = (format.Look ?? TableCellLook.Plain) with { FillHex = fill } });
    }

    public Func<DataTableObject, DataTableObject> SetTableCellBorders(double row, double column, double lastRow, double lastColumn, string hex, double widthPt)
    {
        var color = arguments.Colour(hex, nameof(hex));
        if (!double.IsFinite(widthPt) || widthPt < 0 || widthPt > 100)
            throw new ArgumentOutOfRangeException(nameof(widthPt), $"widthPt must be from 0 to 100 points, not {arguments.Number(widthPt)}.");
        var line = color is { } rgb && widthPt > 0 ? new TableBorderLine($"#{rgb:X6}", widthPt) : null;
        return EditCells(row, column, lastRow, lastColumn, format => format with
        {
            Look = (format.Look ?? TableCellLook.Plain) with { Left = line, Right = line, Top = line, Bottom = line },
        });
    }

    public Func<DataTableObject, DataTableObject> SetTableCellMargins(double row, double column, double lastRow, double lastColumn, double leftPt, double rightPt, double topPt, double bottomPt)
    {
        var margins = new TableCellMargins(Margin(leftPt, nameof(leftPt)), Margin(rightPt, nameof(rightPt)), Margin(topPt, nameof(topPt)), Margin(bottomPt, nameof(bottomPt)));
        return EditCells(row, column, lastRow, lastColumn, format => format with { Margins = margins });
    }

    public Func<DataTableObject, DataTableObject> SetTableCellDirection(double row, double column, double lastRow, double lastColumn, string direction)
    {
        var chosen = arguments.Parse<CellTextDirection>(direction, nameof(direction));
        return EditCells(row, column, lastRow, lastColumn, format => format with { Direction = chosen });
    }

    public Func<DataTableObject, DataTableObject> SetTableStyle(string style)
    {
        var look = presets.Find(style)
            ?? presets.All.FirstOrDefault(candidate => string.Equals(candidate.Name, style, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"'{style}' is not a table style: use one of {string.Join(", ", presets.All.Select(candidate => candidate.Key))}.", nameof(style));
        return table => looks.Apply(table, look, table.Style.HeaderRow, table.Style.ToBanding());
    }

    public Func<DataTableObject, DataTableObject> SetTableBanding(bool headerRow, bool bandedRows, bool bandedColumns, bool firstColumn, bool lastColumn, bool totalRow) =>
        table => styleOptions.Apply(table, new PulseOffice.UI.Controls.Tables.TableLookOptionsChoice(headerRow, new TableBanding
        {
            BandedRows = bandedRows,
            BandedColumns = bandedColumns,
            FirstColumn = firstColumn,
            LastColumn = lastColumn,
            LastRow = totalRow,
        }));

    private Func<DataTableObject, DataTableObject> EditCells(double row, double column, double lastRow, double lastColumn, Func<TableCellFormat, TableCellFormat> change) =>
        table =>
        {
            var range = Cells(table, row, column, lastRow, lastColumn);
            var formats = table.CellFormats.ToList();
            for (var r = range.Top; r <= range.Bottom; r++)
                for (var c = range.Left; c <= range.Right; c++)
                {
                    var at = formats.FindIndex(format => format.Row == r && format.Column == c);
                    var before = at >= 0 ? formats[at] : new TableCellFormat(r, c, CellVerticalAlign.Top);
                    if (at >= 0) formats[at] = change(before);
                    else formats.Add(change(before));
                }
            return table with { CellFormats = formats };
        };

    private int Rows(DataTableObject table) => table.Snapshot.Rows.Count + (table.Style.HeaderRow ? 1 : 0);

    private int DataRow(DataTableObject table, int row) => row - 1 - (table.Style.HeaderRow ? 1 : 0);

    private TableCellRange Cells(DataTableObject table, double row, double column, double lastRow, double lastColumn)
    {
        var rows = Rows(table);
        var columns = table.Snapshot.Columns.Count;
        var top = arguments.Whole(row, nameof(row), rows);
        var bottom = arguments.Whole(lastRow, nameof(lastRow), rows);
        var left = arguments.Whole(column, nameof(column), columns);
        var right = arguments.Whole(lastColumn, nameof(lastColumn), columns);
        if (bottom < top) throw new ArgumentOutOfRangeException(nameof(lastRow), "lastRow comes before row.");
        if (right < left) throw new ArgumentOutOfRangeException(nameof(lastColumn), "lastColumn comes before column.");
        return new TableCellRange(DataRow(table, top), left - 1, DataRow(table, bottom), right - 1);
    }

    private bool Overlaps(TableMerge merge, TableCellRange range) =>
        merge.Row <= range.Bottom && merge.Row + merge.RowSpan - 1 >= range.Top
        && merge.Column <= range.Right && merge.Column + merge.ColumnSpan - 1 >= range.Left;

    private double Margin(double value, string name) =>
        double.IsFinite(value) && value >= 0 && value <= 144
            ? value
            : throw new ArgumentOutOfRangeException(name, $"{name} must be from 0 to 144 points, not {arguments.Number(value)}.");

    private List<TableTextRun> Runs(string runs)
    {
        try
        {
            using var parsed = JsonDocument.Parse(string.IsNullOrWhiteSpace(runs) ? "[]" : runs);
            if (parsed.RootElement.ValueKind != JsonValueKind.Array) throw new ArgumentException("runs must be a JSON array of runs.", nameof(runs));
            return [.. parsed.RootElement.EnumerateArray().Select(Run)];
        }
        catch (JsonException failure)
        {
            throw new ArgumentException($"runs is not valid JSON: {failure.Message}", nameof(runs), failure);
        }
    }

    private TableTextRun Run(JsonElement run)
    {
        if (run.ValueKind != JsonValueKind.Object || !run.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String)
            throw new ArgumentException("Every run is an object with a 'text' string, such as {\"text\":\"Total\",\"bold\":true}.", "runs");
        return new TableTextRun(text.GetString()!)
        {
            Bold = Flag(run, "bold"),
            Italic = Flag(run, "italic"),
            Underline = Flag(run, "underline"),
            Strikethrough = Flag(run, "strikethrough"),
            TextHex = run.TryGetProperty("color", out var color) && color.ValueKind == JsonValueKind.String && arguments.Colour(color.GetString()!, "runs") is { } rgb ? $"#{rgb:X6}" : null,
            FontFamily = run.TryGetProperty("font", out var font) && font.ValueKind == JsonValueKind.String ? font.GetString() : null,
            FontSize = run.TryGetProperty("fontSize", out var size) && size.ValueKind == JsonValueKind.Number
                ? size.GetDouble() is var points && points >= 1 && points <= 400 ? points : throw new ArgumentOutOfRangeException("runs", "fontSize must be from 1 to 400 points.")
                : null,
        };
    }

    private bool? Flag(JsonElement run, string name) =>
        run.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;

    private List<TableCellParagraph> Paragraphs(IReadOnlyList<TableTextRun> runs)
    {
        var paragraphs = new List<TableCellParagraph>();
        var current = new List<TableTextRun>();
        foreach (var run in runs)
        {
            var pieces = run.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (var index = 0; index < pieces.Length; index++)
            {
                if (index > 0)
                {
                    paragraphs.Add(new TableCellParagraph([.. current]));
                    current.Clear();
                }
                if (pieces[index].Length > 0) current.Add(run with { Text = pieces[index] });
            }
        }
        paragraphs.Add(new TableCellParagraph([.. current]));
        return paragraphs;
    }

    private DataSnapshot Filled(DataSnapshot snapshot, int rows, int columns, int row, int column, string text)
    {
        var cells = new List<IReadOnlyList<object?>>();
        for (var r = 0; r < rows; r++)
        {
            var line = new List<object?>();
            for (var c = 0; c < columns; c++)
                line.Add(r == row && c == column ? text : r < snapshot.Rows.Count && c < snapshot.Rows[r].Count ? snapshot.Rows[r][c] : null);
            cells.Add(line);
        }
        var heads = Enumerable.Range(0, columns)
            .Select(c => c < snapshot.Columns.Count ? snapshot.Columns[c] : new DataColumn($"C{c + 1}", DataValueKind.Text))
            .Select((head, c) => row == TableCellFormat.HeaderRow && c == column ? head with { Name = text } : head)
            .ToList();
        return snapshot with { Columns = heads, Rows = cells };
    }
}
