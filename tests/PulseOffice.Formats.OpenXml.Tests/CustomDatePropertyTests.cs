using System.Globalization;
using System.IO.Compression;
using PulseOffice.Document.Metadata;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class CustomDatePropertyTests
{
    private readonly CustomPropertyValueText _values = new();

    [Theory]
    [InlineData("it-IT", "08/12/2026", "2026-12-08")]
    [InlineData("en-US", "12/8/2026", "2026-12-08")]
    [InlineData("de-DE", "08.12.2026", "2026-12-08")]
    [InlineData("fr-FR", "2026-12-08", "2026-12-08")]
    public void A_typed_date_is_stored_in_iso_form(string culture, string typed, string expected)
    {
        var local = CultureInfo.GetCultureInfo(culture);
        Assert.True(_values.TryStore(CustomPropertyKind.Date, typed, local, out var stored));
        Assert.Equal(expected, stored);
        Assert.True(_values.TryStore(CustomPropertyKind.Date, _values.Display(CustomPropertyKind.Date, stored, local), local, out var again));
        Assert.Equal(stored, again);
    }

    [Fact]
    public void A_text_that_is_not_a_date_is_refused()
    {
        Assert.False(_values.TryStore(CustomPropertyKind.Date, "domani", CultureInfo.GetCultureInfo("it-IT"), out _));
        Assert.False(_values.TryStore(CustomPropertyKind.Number, "dodici", CultureInfo.GetCultureInfo("it-IT"), out _));
    }

    [Fact]
    public void A_date_crosses_ods_and_xlsx_in_iso_form()
    {
        var source = Workbook.CreateDefault();
        source.Properties.Custom["Scadenza"] = "2026-12-08";
        source.Properties.CustomKinds["Scadenza"] = CustomPropertyKind.Date;

        using var ods = new MemoryStream();
        new OdsWriter().Write(source, ods);
        ods.Position = 0;
        using (var archive = new ZipArchive(ods, ZipArchiveMode.Read, leaveOpen: true))
        using (var reader = new StreamReader(archive.GetEntry("meta.xml")!.Open()))
            Assert.Contains("meta:value-type=\"date\">2026-12-08<", reader.ReadToEnd());
        ods.Position = 0;
        var fromOds = new OdsReader().Read(ods).Value!.Properties;
        Assert.Equal(CustomPropertyKind.Date, fromOds.KindOf("Scadenza"));
        Assert.Equal("2026-12-08", fromOds.Custom["Scadenza"]);

        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(source, xlsx);
        xlsx.Position = 0;
        using (var archive = new ZipArchive(xlsx, ZipArchiveMode.Read, leaveOpen: true))
        using (var reader = new StreamReader(archive.GetEntry("docProps/custom.xml")!.Open()))
            Assert.Contains("2026-12-08T00:00:00Z</vt:filetime>", reader.ReadToEnd());
        xlsx.Position = 0;
        var fromXlsx = new XlsxReader().Read(xlsx).Value!.Properties;
        Assert.Equal(CustomPropertyKind.Date, fromXlsx.KindOf("Scadenza"));
        Assert.Equal("08/12/2026", _values.Display(CustomPropertyKind.Date, fromXlsx.Custom["Scadenza"], CultureInfo.GetCultureInfo("it-IT")));
    }

    [Fact]
    public void A_date_typed_in_a_local_form_is_not_written_as_a_date_value()
    {
        var source = Workbook.CreateDefault();
        source.Properties.Custom["Scadenza"] = "08/12/2026";
        source.Properties.CustomKinds["Scadenza"] = CustomPropertyKind.Date;
        using var ods = new MemoryStream();
        new OdsWriter().Write(source, ods);
        ods.Position = 0;
        Assert.Equal(CustomPropertyKind.Text, new OdsReader().Read(ods).Value!.Properties.KindOf("Scadenza"));
    }
}
