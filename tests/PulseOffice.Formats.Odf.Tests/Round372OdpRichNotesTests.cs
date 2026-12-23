using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round372OdpRichNotesTests
{
    private readonly ThemeCatalog _themes = new();
    private readonly MasterFactory _masters = new();

    [Fact]
    public void Bold_runs_bullets_and_levels_in_notes_cross_odp()
    {
        var theme = _themes.Find("Light")!;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.NotesText = new RichText(PlaceholderRole.Body,
        [
            new TextParagraph("say this") { FontSize = 12, Runs = [new TextRun("say "), new TextRun("this") { Bold = true }] },
            new TextParagraph("detail") { FontSize = 12, Bullet = true, BulletLevel = 1 },
        ]);

        using var stream = new MemoryStream();
        new OdpWriter().Write(deck, stream);
        stream.Position = 0;
        var back = new OdpReader(_themes, _masters).Read(stream).Value!.Slides[0];

        Assert.Equal("say this\ndetail", back.Notes);
        Assert.Contains(back.NotesText.Paragraphs[0].EffectiveRuns(), run => run.Text == "this" && run.Bold);
        Assert.True(back.NotesText.Paragraphs[1].Bullet);
        Assert.Equal(1, back.NotesText.Paragraphs[1].BulletLevel);
    }
}
