using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Embedding;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Exchange;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class SheetRangeLinkReaderTests : IDisposable
{
    private readonly SpreadsheetFormatRegistry _formats = new([new OdsSpreadsheetReader()], [new OdsSpreadsheetWriter()], new PulseOffice.Formats.Intake.DocumentIntake());
    private readonly string _folder = Directory.CreateTempSubdirectory("range-link").FullName;

    private SheetRangeLinkReader Reader() => new(_formats,
        new SheetRangeCapture(new CellPresenter(new NumberFormatter(CultureInfo.InvariantCulture, serial => DateTime.FromOADate(serial))),
            _formats, new ExchangeCellStyles(), NullLogger<SheetRangeCapture>.Instance),
        new PulseOffice.Shell.DocumentWorkspace());

    private string Save(double value)
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].SetValue(new CellAddress(0, 0), CellValue.Number(value));
        workbook.Sheets[0].SetValue(new CellAddress(0, 1), CellValue.Text("label"));
        var path = Path.Combine(_folder, "source.ods");
        using var stream = File.Create(path);
        Assert.True(_formats.WriterFor(_formats.Native)!.Write(workbook, stream).Succeeded);
        return path;
    }

    [Fact]
    public async Task A_link_reads_the_current_content_of_its_source_and_a_broken_source_gives_nothing()
    {
        var path = Save(1);
        var link = new SheetRangeLink(path, Workbook.CreateDefault().Sheets[0].Name, "A1:B1");
        var reader = Reader();

        Assert.Equal("1", (await reader.ReadAsync(link, CancellationToken.None))!.At(0, 0).Text);
        Save(2);
        var refreshed = await reader.ReadAsync(link, CancellationToken.None);

        Assert.Equal("2", refreshed!.At(0, 0).Text);
        Assert.Equal("label", refreshed.At(0, 1).Text);
        Assert.Equal(link, refreshed.Source);
        Assert.Null(await reader.ReadAsync(link with { Source = Path.Combine(_folder, "gone.ods") }, CancellationToken.None));
        Assert.Null(await reader.ReadAsync(link with { Sheet = "Missing" }, CancellationToken.None));
    }

    public void Dispose() => Directory.Delete(_folder, true);
}
