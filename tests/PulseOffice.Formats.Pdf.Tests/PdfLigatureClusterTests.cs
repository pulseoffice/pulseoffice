using System.Text;
using PulseOffice.Formats.Pdf.Fonts;
using PulseOffice.Foundation.Pages;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Formats.Pdf.Tests;

public sealed class PdfLigatureClusterTests
{
    private sealed class Runs(PrintGlyphRun run) : IPrintableDocument
    {
        public PageSetup Setup { get; } = new() { Paper = new PaperCatalog().Default };

        public int PageCount => 1;

        public void PaintPage(int index, IPageCanvas canvas) => canvas.DrawGlyphs(run);
    }

    private static string Written(IReadOnlyList<double> advances)
    {
        using var stream = new MemoryStream();
        var run = new PrintGlyphRun("Affitto", 50, 100, new PrintFont("Helvetica", 12), PrintColor.Black, advances);
        Assert.True(new PdfExporter(new StandardPdfFonts(new PdfFontMetrics())).Write(new Runs(run), stream, new PdfExportOptions("Ligature", Compress: false)).Succeeded);
        return Encoding.Latin1.GetString(stream.ToArray());
    }

    [Theory]
    [InlineData(new[] { 8.0, 9.0, 0.0, 0.0, 3.3, 3.3, 6.7 })]
    [InlineData(new[] { 8.0, 0.0, 0.0, 9.0, 3.3, 3.3, 6.7 })]
    public void A_ligature_cluster_is_written_as_one_forward_group(double[] advances)
    {
        var raw = Written(advances);

        Assert.Contains("ffi", raw, StringComparison.Ordinal);
        Assert.Contains("Affitto", new PdfProbe(Encoding.Latin1.GetBytes(raw)).ExtractText(), StringComparison.Ordinal);
    }
}
