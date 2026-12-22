using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Styling;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round354NamedStyleNeutralsTests
{
    [Fact]
    public void The_default_cell_style_states_automatic_colour_and_no_underline_type()
    {
        var workbook = Workbook.CreateDefault();
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        string styles;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        using (var reader = new StreamReader(archive.GetEntry("styles.xml")!.Open()))
            styles = reader.ReadToEnd();

        Assert.DoesNotContain("text-underline-type=\"single\"", styles, StringComparison.Ordinal);
        Assert.DoesNotContain("fo:color=\"#000000\"", styles, StringComparison.Ordinal);

        stream.Position = 0;
        var back = new OdsReader().Read(stream).Value!;
        Assert.Equal(CellFont.Default.ColorHex, back.NamedStyles.StyleOf(back.NamedStyles.Find("Default")!).Font.ColorHex);
    }
}
