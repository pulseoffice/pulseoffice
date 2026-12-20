using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class QueueBlockL6OdsViewSettingsTests
{
    [Fact]
    public void Formulas_headers_and_sheet_tabs_cross_ods_settings()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].ShowFormulas = true;
        workbook.Sheets[0].ShowHeaders = false;
        workbook.ShowSheetTabs = false;
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);

        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var reader = new StreamReader(zip.GetEntry("settings.xml")!.Open());
            var settings = reader.ReadToEnd();
            Assert.Contains("config:name=\"HasSheetTabs\" config:type=\"boolean\">false<", settings);
            Assert.Contains("config:name=\"HasColumnRowHeaders\" config:type=\"boolean\">false<", settings);
        }

        stream.Position = 0;
        var read = new OdsReader().Read(stream).Value!;
        Assert.Equal((true, false, false), (read.Sheets[0].ShowFormulas, read.Sheets[0].ShowHeaders, read.ShowSheetTabs));
    }
}
