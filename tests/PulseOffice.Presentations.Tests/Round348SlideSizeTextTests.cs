using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round348SlideSizeTextTests
{
    [Fact]
    public void Fitting_a_wide_slide_into_a_standard_one_scales_its_text()
    {
        var text = new TextElement
        {
            Id = "t",
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(10), Twip.FromCentimeters(2)),
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph("Hello") { FontSize = 40, Runs = [new TextRun("Hello") { FontSize = 40 }] }]),
        };

        var fitted = (TextElement)new SlideResize().Fit(text, SlideSize.Widescreen, SlideSize.Standard);

        var factor = (double)SlideSize.Standard.Width.Value / SlideSize.Widescreen.Width.Value;
        Assert.Equal(Math.Round(40 * factor * 2, MidpointRounding.AwayFromZero) / 2, fitted.Text.Paragraphs[0].FontSize);
        Assert.Equal(fitted.Text.Paragraphs[0].FontSize, fitted.Text.Paragraphs[0].Runs[0].FontSize);
        Assert.True(fitted.Bounds.Width.Value < text.Bounds.Width.Value);
    }
}
