using PulseOffice.Documents.Fields;
using PulseOffice.Formats;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Platform;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Documents.UI.Shell;

public interface IMergeFileReader
{
    IReadOnlyList<FileFilter> Filters { get; }

    bool Reads(string path);

    OperationResult<MergeData> Read(string path, Stream stream);
}

public sealed class MergeFileReader(ISpreadsheetFormatRegistry formats, ICellPresenter presenter) : IMergeFileReader
{
    private const double UnboundedWidth = 1000;

    public IReadOnlyList<FileFilter> Filters =>
    [
        new(string.Join(", ", formats.ReadableFormats.Select(format => format.DisplayName)),
            [.. formats.ReadableFormats.SelectMany(format => format.Extensions).Select(extension => extension.TrimStart('.')).Distinct(StringComparer.OrdinalIgnoreCase)]),
    ];

    public bool Reads(string path) => formats.ReaderFor(path) is not null;

    public OperationResult<MergeData> Read(string path, Stream stream)
    {
        var read = formats.Read(path, stream);
        if (!read.Succeeded || read.Value is not { Sheets.Count: > 0 } workbook) return OperationResult<MergeData>.Fail([.. read.Diagnostics]);
        if (workbook.Sheets.FirstOrDefault(candidate => candidate.UsedRange() is not null) is not { } sheet || sheet.UsedRange() is not { } range)
            return OperationResult<MergeData>.Ok(MergeData.Empty, read.Diagnostics);
        var rows = Enumerable.Range(range.Start.Row, range.End.Row - range.Start.Row + 1)
            .Select(row => (IReadOnlyList<string>)[.. Enumerable.Range(range.Start.Column, range.End.Column - range.Start.Column + 1).Select(column => Text(workbook, sheet, new CellAddress(row, column)))])
            .ToList();
        var columns = rows[0].Select((name, index) => name.Trim() is { Length: > 0 } trimmed ? trimmed : ColumnName(index)).ToList();
        var data = rows.Skip(1).Where(row => row.Any(value => value.Length > 0)).ToList();
        return OperationResult<MergeData>.Ok(new MergeData(columns, data), read.Diagnostics);
    }

    private string Text(Workbook workbook, Worksheet sheet, CellAddress address)
    {
        var cell = sheet[address] with { StyleId = sheet.StyleIdAt(address) };
        return cell.Value.Kind == PulseOffice.Sheets.Values.ValueKind.Empty
            ? string.Empty
            : presenter.Present(cell, workbook.Styles, workbook.NumberFormats, UnboundedWidth).Text;
    }

    private string ColumnName(int index)
    {
        var name = string.Empty;
        for (var value = index + 1; value > 0; value = (value - 1) / 26) name = (char)('A' + (value - 1) % 26) + name;
        return name;
    }
}
