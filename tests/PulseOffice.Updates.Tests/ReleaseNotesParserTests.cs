using Xunit;

namespace PulseOffice.Updates.Tests;

public sealed class ReleaseNotesParserTests
{
    private readonly ReleaseNotesParser _parser = new();

    [Fact]
    public void Markdown_becomes_headings_bullets_and_bold_spans_without_markers()
    {
        var blocks = _parser.Parse(
            "## What's new\r\n* Fix by @a in [#12](https://x/12)\r\n- `code` and *emphasis*\r\n\r\n**Full Changelog**: https://github.com/x/compare/v1...v2");

        Assert.Equal(
            [ReleaseNotesBlockKind.Heading, ReleaseNotesBlockKind.Bullet, ReleaseNotesBlockKind.Bullet, ReleaseNotesBlockKind.Paragraph],
            blocks.Select(block => block.Kind));
        Assert.Equal("What's new", blocks[0].Text);
        Assert.Equal("Fix by @a in #12", blocks[1].Text);
        Assert.Equal("code and emphasis", blocks[2].Text);
        Assert.Equal(new ReleaseNotesSpan("Full Changelog", true), blocks[3].Spans[0]);
        Assert.Equal(": https://github.com/x/compare/v1...v2", blocks[3].Spans[1].Text);
        Assert.DoesNotContain(blocks, block => block.Text.Contains('*') || block.Text.Contains('#') && block.Kind == ReleaseNotesBlockKind.Heading);
    }
}
