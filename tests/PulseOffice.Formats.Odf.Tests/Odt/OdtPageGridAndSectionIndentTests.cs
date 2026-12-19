using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests.Odt;

public sealed class OdtPageGridAndSectionIndentTests
{
    [Fact]
    public void Footnote_maximum_text_grid_and_section_indents_survive()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var page = document.Styles.Page.All[0];
        page.FootnoteMaximumHeight = Twip.FromCentimeters(3);
        page.TextGrid = new PageTextGrid { Mode = TextGridMode.LinesAndCharacters, LinesPerPage = 30, BaseHeight = 16, RubyHeight = 4, CharacterWidth = 11, Print = true, Color = 0xFF336699 };
        document.Body.Replace([new SectionBlock("s1", "Section1", new BlockContainer([new ParagraphBlock("p", "x")])) { IndentLeft = Twip.FromPoints(18), IndentRight = Twip.FromPoints(9) }]);

        var back = OdtRoundTripTests.RoundTrip(document);

        var read = back.Styles.Page.Find(page.Name)!;
        Assert.InRange(read.FootnoteMaximumHeight.Value, Twip.FromCentimeters(3).Value - 2, Twip.FromCentimeters(3).Value + 2);
        Assert.Equal(page.TextGrid, read.TextGrid);
        var section = Assert.IsType<SectionBlock>(back.Body[0]);
        Assert.Equal(Twip.FromPoints(18), section.IndentLeft);
        Assert.Equal(Twip.FromPoints(9), section.IndentRight);
    }
}
