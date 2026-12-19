using System.Globalization;
using PulseOffice.Documents.UI.Shell;
using PulseOffice.Formats;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class MergeFileReaderTests
{
    [Fact]
    public void First_sheet_gives_headed_columns_and_displayed_values()
    {
        var book = new Workbook();
        var sheet = book.AddSheet("People");
        sheet.SetValue(new CellAddress(1, 1), CellValue.Text("Name"));
        sheet.SetValue(new CellAddress(1, 3), CellValue.Text("Age"));
        sheet.SetValue(new CellAddress(2, 1), CellValue.Text("Ada"));
        sheet.SetValue(new CellAddress(2, 3), CellValue.Number(36));
        sheet.SetValue(new CellAddress(4, 1), CellValue.Text("Grace"));
        var reader = new MergeFileReader(new OneBook(book), new CellPresenter(new NumberFormatter(CultureInfo.InvariantCulture, DateTime.FromOADate)));

        var data = reader.Read("people.ods", Stream.Null).Value!;

        Assert.Equal(["Name", "B", "Age"], data.Columns);
        Assert.Equal(2, data.Rows.Count);
        Assert.Equal("36", data.Value(0, "Age"));
        Assert.Equal("Grace", data.Value(1, "Name"));
    }

    private sealed class OneBook(Workbook book) : ISpreadsheetFormatRegistry
    {
        public IReadOnlyList<SpreadsheetFormat> ReadableFormats => [];

        public IReadOnlyList<SpreadsheetFormat> WritableFormats => [];

        public SpreadsheetFormat Native => throw new NotSupportedException();

        public ISpreadsheetReader? ReaderFor(string path) => null;

        public ISpreadsheetWriter? WriterFor(string path) => null;

        public ISpreadsheetWriter? WriterFor(SpreadsheetFormat format) => null;

        public ISpreadsheetReader? ReaderForContent(Stream stream) => null;

        public OperationResult<Workbook> Read(string path, Stream stream) => OperationResult<Workbook>.Ok(book);
    }
}
