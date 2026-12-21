using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Inline;
using PulseOffice.Documents.Layout.Measurement;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class LinuxF12FontFallbackTests
{
    private sealed class LatinOnly : IGlyphCoverage
    {
        public bool[] Missing(FontKey font, string text) => [.. text.Select(character => font.Family == "Serif" && character is >= '֐' and <= '׿')];
    }

    private sealed class HebrewFallback : IFontFallback
    {
        public string? FamilyFor(int codePoint, FontKey font) => codePoint is >= 0x0590 and <= 0x05FF ? "Hebrew" : null;
    }

    private readonly FixedPitchMeasurer _measurer = new(0.5, 0.25);

    [Fact]
    public void Characters_the_font_lacks_are_measured_in_the_fallback_family()
    {
        var typesetter = new RunTypesetter(_measurer, new TextCaseMapping(), new LayoutOptions(), new AsianScriptRanges(), new LatinOnly(), new HebrewFallback());

        var run = typesetter.Typeset(new TextRun("ab שלום עולם cd"), new FontKey("Serif", 12, false, false));

        Assert.Equal(["Serif", "Hebrew", "Serif"], run.Spans.Select(span => span.Font.Family));
        Assert.Equal("שלום עולם", run.Text[run.Spans[1].Start..run.Spans[1].End].Trim());
    }

    private sealed class NoMask : IGlyphCoverage
    {
        public bool[] Missing(FontKey font, string text) => [.. text.Select(character => font.Family == "Serif" && character is '■' or '★')];
    }

    private sealed class TallFallback : IFontFallback
    {
        public string? FamilyFor(int codePoint, FontKey font) => "Tall";
    }

    [Fact]
    public void The_redaction_mask_keeps_the_line_height_of_its_own_font()
    {
        var typesetter = new RunTypesetter(_measurer, new TextCaseMapping(), new LayoutOptions(), new AsianScriptRanges(), new NoMask(), new TallFallback());

        var run = typesetter.Typeset(new TextRun("a■■★b"), new FontKey("Serif", 12, false, false));

        Assert.Equal([("Serif", "Serif"), ("Tall", "Serif"), ("Tall", "Tall"), ("Serif", "Serif")], run.Spans.Select(span => (span.Font.Family, span.LineFont.Family)));
    }

    private sealed class EmojiFallback : IFontFallback
    {
        public string? FamilyFor(int codePoint, FontKey font) => codePoint >= 0x1F000 ? "Emoji" : null;
    }

    private sealed class NoEmoji : IGlyphCoverage
    {
        public bool[] Missing(FontKey font, string text) => [.. text.Select(character => font.Family == "Serif" && char.IsSurrogate(character))];
    }

    [Fact]
    public void A_space_after_an_emoji_is_measured_in_the_text_font()
    {
        var typesetter = new RunTypesetter(_measurer, new TextCaseMapping(), new LayoutOptions(), new AsianScriptRanges(), new NoEmoji(), new EmojiFallback());

        var run = typesetter.Typeset(new TextRun("a \U0001F642 \U0001F44D z"), new FontKey("Serif", 12, false, false));

        Assert.All(run.Spans.Where(span => span.Font.Family == "Emoji"), span => Assert.DoesNotContain(' ', run.Text[span.Start..span.End]));
    }

    [Theory]
    [InlineData('­')]
    [InlineData('‎')]
    [InlineData('‏')]
    [InlineData('⁠')]
    public void Invisible_format_characters_take_no_room(char invisible)
    {
        Assert.Equal(0, _measurer.Advances(new FontKey("Serif", 12, false, false), invisible.ToString())[0]);
    }
}
