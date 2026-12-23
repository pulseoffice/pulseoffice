using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round372PptxRichNotesTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    [Fact]
    public void Bold_runs_bullets_and_levels_in_notes_cross_pptx()
    {
        var theme = _themes.Find("Light")!;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.NotesText = new RichText(PlaceholderRole.Body,
        [
            new TextParagraph("say this") { FontSize = 12, Runs = [new TextRun("say ") , new TextRun("this") { Bold = true }] },
            new TextParagraph("detail") { FontSize = 12, Bullet = true, BulletLevel = 1 },
        ]);

        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        var back = new PptxReader(_themes, _masters).Read(buffer).Value!.Slides[0];

        Assert.Equal("say this\ndetail", back.Notes);
        Assert.Contains(back.NotesText.Paragraphs[0].EffectiveRuns(), run => run.Text == "this" && run.Bold);
        Assert.DoesNotContain(back.NotesText.Paragraphs[0].EffectiveRuns(), run => run.Text.StartsWith("say", StringComparison.Ordinal) && run.Bold);
        Assert.True(back.NotesText.Paragraphs[1].Bullet);
        Assert.Equal(1, back.NotesText.Paragraphs[1].BulletLevel);
    }
}
