using PulseOffice.Exchange.Description;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Exchange.Tests;

public sealed class ParagraphLineSpacingDescriptionTests
{
    private readonly ContentDescriber _describer = new();

    [Fact]
    public void A_proportional_line_height_is_reported_as_the_line_spacing()
    {
        var description = _describer.Paragraph(new TextParagraph("double") { LineHeight = ParagraphLineHeight.Proportional(2) });

        Assert.Equal(2.0, description["lineSpacing"]);
    }

    [Fact]
    public void An_exact_line_height_leaves_the_line_spacing_factor_and_is_described_with_its_mode()
    {
        var description = _describer.Paragraph(new TextParagraph("exact") { LineSpacing = 1.5, LineHeight = ParagraphLineHeight.Exact(18) });

        Assert.Equal(1.5, description["lineSpacing"]);
        var height = Assert.IsAssignableFrom<IDictionary<string, object?>>(description["lineHeight"]);
        Assert.Equal("Exact", height["mode"]);
    }
}
