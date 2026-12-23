using Avalonia.Controls;
using PulseOffice.Document.Commands;
using PulseOffice.Presentations;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Editing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round372DeckTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class BlankPictures : Motion.IDeckSlidePictures
    {
        public Control Create(Presentation deck, Slide slide, double width, double height, Motion.SlidePictureOptions? options = null) => new Border();
    }

    private static RichTextFieldServices Services()
    {
        var composer = new PulseOffice.UI.Controls.Text.Rich.TextFrameComposer(new ListLabels());
        return new RichTextFieldServices(composer, new PulseOffice.UI.Controls.Text.Rich.RichTextFramePainter(composer),
            new PulseOffice.UI.Controls.Text.Rich.TextCaretGeometry(), new PlainTextPositions(),
            new InlineEditingServices(new CaretRowNavigation(), new PulseOffice.Text.Input.PreeditComposer(), null), new CaretWord(), new TextEditSplice(), new PulseOffice.UI.Controls.Text.TextEditingFocus());
    }

    [Fact]
    public Task A_format_in_the_notes_field_makes_the_word_bold_and_keeps_the_other_runs() => Session.Dispatch(() =>
    {
        var field = new RichTextField(Services(), 14.0 / 12);
        var notes = new RichText(PlaceholderRole.Body, [new TextParagraph("say it plainly") { FontSize = 12, Runs = [new TextRun("say it ") { Italic = true }, new TextRun("plainly")] }]);
        field.Load(notes, new Theme { Name = "t" });
        field.Box.SelectionStart = 8;
        field.Box.SelectionEnd = 8;

        field.Format((text, range) => new RichTextFormatter().SetChar(text, range, CharAttribute.Bold, true));

        var runs = field.Text.Paragraphs[0].EffectiveRuns();
        Assert.Contains(runs, run => run.Text == "plainly" && run.Bold);
        Assert.Contains(runs, run => run.Text.StartsWith("say", StringComparison.Ordinal) && run.Italic && !run.Bold);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Rich_notes_are_one_undo_step_and_the_plain_accessor_follows_them()
    {
        var deck = new Presentation();
        var history = new UndoStack();
        var actions = new DeckActions(deck, history, new SlideFactory(), new FakeTextCatalog());
        var slide = actions.AddSlide(SlideLayout.Blank, -1)!;
        var rich = new RichText(PlaceholderRole.Body, [new TextParagraph("point") { Bullet = true, BulletLevel = 1, Runs = [new TextRun("point") { Bold = true }] }]);

        actions.SetNotes(slide, rich);
        Assert.Equal("point", slide.Notes);
        Assert.True(slide.NotesText.Paragraphs[0].Runs[0].Bold);

        history.Undo();
        Assert.True(slide.NotesText.IsEmpty);
        history.Redo();
        Assert.Equal(1, slide.NotesText.Paragraphs[0].BulletLevel);
    }

    [Fact]
    public Task The_selected_slide_of_a_custom_show_moves_up_and_down_from_the_keyboard_commands() => Session.Dispatch(() =>
    {
        var deck = new Presentation();
        var actions = new DeckActions(deck, new UndoStack(), new SlideFactory(), new FakeTextCatalog());
        for (var index = 0; index < 3; index++) actions.AddSlide(SlideLayout.Blank, -1);
        var view = new CustomShowsView(deck, new FakeTextCatalog(), new BlankPictures(), new CustomShowEditing());
        view.AddShow();
        for (var index = 0; index < 3; index++) view.AddToShow(index, index);
        var ids = deck.Slides.Select(slide => slide.Id).ToList();

        view.MoveSelectedInShow(-1);
        Assert.Equal([ids[0], ids[2], ids[1]], view.CurrentIds);
        view.MoveSelectedInShow(1);
        Assert.Equal(ids, view.CurrentIds);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void A_typing_pause_applies_the_pending_outline_once()
    {
        var pause = new OutlineTypingPause(TimeSpan.FromMinutes(1));
        var applied = 0;
        pause.Restart(() => applied++);
        pause.Restart(() => applied += 10);
        pause.Flush();
        pause.Flush();
        Assert.Equal(10, applied);
    }
}
