using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Text.Rich.Tests;

public sealed class FontSizeStepTests
{
    [Theory]
    [InlineData(18, true, 20)]
    [InlineData(18, false, 16)]
    [InlineData(13, true, 14)]
    [InlineData(13, false, 12)]
    [InlineData(300, true, 300)]
    [InlineData(6, false, 6)]
    public void Font_size_steps_move_along_the_standard_sizes(double size, bool larger, double expected)
    {
        var text = new RichText(PlaceholderRole.Body, [new TextParagraph("ab") { Runs = [new TextRun("ab") { FontSize = size }] }]);

        var stepped = new RichTextFormatter().StepSize(text, null, larger);

        Assert.Equal(expected, Assert.Single(stepped.Paragraphs[0].Runs).FontSize);
    }
}
