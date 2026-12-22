using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round348ReplaceFontsTests
{
    [Fact]
    public void Replacing_a_font_reaches_text_runs_and_shape_text_only()
    {
        var box = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(4), Twip.FromCentimeters(2));
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(new TextElement
        {
            Id = "t", Bounds = box,
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph("ab") { Runs = [new TextRun("a") { Font = "Arial" }, new TextRun("b") { Font = "Georgia" }] }]),
        });
        slide.Add(new ObjectElement { Id = "o", Bounds = box, Content = new ShapeObject { Id = "o", Shape = ShapeKind.Rectangle, Style = ShapeStyle.Default with { Text = ShapeTextStyle.Default with { Family = "arial" } } } });
        var deck = new Presentation();
        deck.AddExisting(slide);
        var fonts = new DeckFontReplacement();

        var theme = new[] { deck.Theme.Fonts.Major, deck.Theme.Fonts.Minor }.OfType<string>();
        Assert.Equal(new[] { "Arial", "Georgia" }.Concat(theme).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase), fonts.Used(deck));
        var text = (TextElement)fonts.Replace(slide.Find("t")!, "Arial", "Inter");
        var shape = (ShapeObject)((ObjectElement)fonts.Replace(slide.Find("o")!, "Arial", "Inter")).Content;

        Assert.Equal(["Inter", "Georgia"], text.Text.Paragraphs[0].Runs.Select(run => run.Font));
        Assert.Equal("Inter", shape.Style.Text.Family);
    }
}
