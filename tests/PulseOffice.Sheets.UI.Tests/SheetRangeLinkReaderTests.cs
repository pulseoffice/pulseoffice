using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Exchange;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public abstract class SheetRangeLinkBench : IDisposable
{
    protected PulseOffice.Platform.IHostSystem _host = new PulseOffice.Platform.FixedHostSystem(PulseOffice.Platform.HostSystemKind.Linux);

    private readonly SpreadsheetFormatRegistry _formats = new([new OdsSpreadsheetReader()], [new OdsSpreadsheetWriter()], new PulseOffice.Formats.Intake.DocumentIntake());
    private readonly ServiceProvider _services = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
    protected readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("range-link").FullName;

    private sealed class PlainMeasure : PulseOffice.Printing.Svg.ISvgPageWriter
    {
        public string Page(PulseOffice.Printing.IPrintableDocument document, int index) => new PulseOffice.Printing.Svg.SvgPageWriter(
            new PulseOffice.Printing.AverageAdvanceTextMeasure(), new PulseOffice.Drawing.Shapes.ArcFlattener(), null!, new PulseOffice.Printing.TextDecorationPainter()).Page(document, index);

        public string InlinePage(PulseOffice.Printing.IPrintableDocument document, int index, string idPrefix) => throw new NotSupportedException();
    }

    protected SheetRangeLinkReader Reader(PulseOffice.Shell.IDocumentWorkspace? workspace = null)
    {
        var presenter = new CellPresenter(new NumberFormatter(CultureInfo.InvariantCulture, serial => DateTime.FromOADate(serial)));
        return new SheetRangeLinkReader(_formats, new SheetRangeCapture(presenter, _formats, new ExchangeCellStyles(), new CellDisclosure(), NullLogger<SheetRangeCapture>.Instance),
            new SheetRangePicture(presenter, new PulseOffice.Printing.HeaderFooterFields(), null!, null!, new PlainMeasure()), new RangeDigests(), _services.GetRequiredService<PulseOffice.Sheets.Engine.Recalculation.ICalculationEngineFactory>(), workspace ?? new PulseOffice.Shell.DocumentWorkspace(), _host,
            NullLogger<SheetRangeLinkReader>.Instance);
    }

    protected string Save(double value, string name = "source.ods")
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].SetValue(new CellAddress(0, 0), CellValue.Number(value));
        workbook.Sheets[0].SetValue(new CellAddress(0, 1), CellValue.Text("label"));
        var path = Path.Combine(_folder, name);
        using var stream = File.Create(path);
        Assert.True(_formats.WriterFor(_formats.Native)!.Write(workbook, stream).Succeeded);
        return path;
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
        GC.SuppressFinalize(this);
    }
}

public sealed class SheetRangeLinkReaderTests : SheetRangeLinkBench
{
    [Fact]
    public async Task Links_read_the_current_content_of_their_source_as_table_and_vector_picture_and_a_broken_source_gives_nothing()
    {
        var path = Save(1);
        var link = new SheetRangeLink(path, Workbook.CreateDefault().Sheets[0].Name, "A1:B1");
        LinkedRange[] wanted = [new("t", link, RangeLinkForm.Table), new("p", link, RangeLinkForm.Picture),
            new("gone", link with { Source = Path.Combine(_folder, "gone.ods") }, RangeLinkForm.Table), new("sheet", link with { Sheet = "Missing" }, RangeLinkForm.Table)];
        var reader = Reader();

        var first = await reader.ReadAsync(wanted, CancellationToken.None);
        var stamp = reader.Stamp(path);
        var same = await reader.ReadAsync([wanted[0] with { Link = first[0].Link }, wanted[1] with { Link = first[1].Link }], CancellationToken.None);
        Save(22);
        var refreshed = await reader.ReadAsync([wanted[0] with { Link = first[0].Link }, wanted[1] with { Link = first[1].Link }], CancellationToken.None);

        Assert.Equal(["t", "p"], first.Select(reading => reading.Range.Id));
        Assert.Equal("1", first[0].Grid!.At(0, 0).Text);
        Assert.Equal(ExchangeFlavor.Svg, first[1].Picture!.Flavor);
        Assert.Contains("label", first[1].Picture!.AsText(), StringComparison.Ordinal);
        Assert.All(first, reading => Assert.True(reading.IsNew));
        Assert.All(same, reading => Assert.False(reading.IsNew));
        Assert.All(refreshed, reading => Assert.True(reading.IsNew));
        Assert.Equal("22", refreshed[0].Grid!.At(0, 0).Text);
        Assert.NotEqual(stamp, reader.Stamp(path));
        Assert.Null(reader.Stamp(wanted[2].Link.Source));
    }
}
