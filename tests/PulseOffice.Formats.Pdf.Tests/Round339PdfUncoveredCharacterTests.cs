using PulseOffice.Formats.Pdf.Fonts;
using PulseOffice.Platform;
using PulseOffice.Printing;
using PulseOffice.Typography.OpenType;
using PulseOffice.Typography.OpenType.Metrics;
using PulseOffice.Typography.Shaping;
using PulseOffice.Typography.Subsetting;
using Xunit;

namespace PulseOffice.Formats.Pdf.Tests;

public sealed class Round339PdfUncoveredCharacterTests
{
    [Fact]
    public void A_character_no_font_covers_stays_in_an_embedded_font_instead_of_a_standard_one()
    {
        var installed = new IndexedFontLocator(new SystemFontDirectories(new SystemEnvironmentVariables(), ((IHostSystem)new RuntimeHostSystem()).Family), new OpenTypeReader(), new FontMetricsReader());
        if (new PdfFallbackFonts().Families.All(family => installed.Find(family, false, false) is null)) return;
        var fonts = new PdfFontSetFactory(new PdfFaceLocator(installed, installed), new PdfFallbackFonts(), new TrueTypeSubsetter(), new ToUnicodeWriter(),
            new PdfFontMetrics(), new HarfBuzzTextShaper(), new ComplexScriptSegmenter()).Create();

        var shown = fonts.Show("\U000F0001", new PrintFont("No Such Family", 12));

        Assert.All(shown, part => Assert.NotNull(part.Font.Face));
        Assert.Contains(fonts.Diagnostics, diagnostic => diagnostic.Code == "PDF012");
    }
}
