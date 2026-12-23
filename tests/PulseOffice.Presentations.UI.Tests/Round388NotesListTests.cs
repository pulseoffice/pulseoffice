using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Editing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round388NotesListTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static RichTextFieldServices Services()
    {
        var composer = new PulseOffice.UI.Controls.Text.Rich.TextFrameComposer(new ListLabels());
        return new RichTextFieldServices(composer, new PulseOffice.UI.Controls.Text.Rich.RichTextFramePainter(composer),
            new PulseOffice.UI.Controls.Text.Rich.TextCaretGeometry(), new PlainTextPositions(),
            new InlineEditingServices(new CaretRowNavigation(), new PulseOffice.Text.Input.PreeditComposer(), null), new CaretWord(), new TextEditSplice(),
            new PulseOffice.UI.Controls.Text.TextEditingFocus());
    }

    [Fact]
    public Task Bullets_reach_every_selected_paragraph_after_the_focus_left_the_field() => Session.Dispatch(() =>
    {
        var pane = new DeckNotesPane(new FakeTextCatalog(), Services(), 90, 220);
        var other = new TextBox();
        var window = new Window { Content = new StackPanel { Children = { pane, other } } };
        window.Show();
        try
        {
            pane.Box.Text = "Primo punto\nSecondo";
            pane.Box.Focus();
            pane.Box.SelectionStart = 0;
            pane.Box.SelectionEnd = pane.Box.Text.Length;
            other.Focus();
            Dispatcher.UIThread.RunJobs();

            var formatter = new RichTextFormatter();
            pane.Field.Format((text, range) => formatter.ToggleBullets(text, range));

            Assert.All(pane.Field.Text.Paragraphs, paragraph => Assert.True(paragraph.Bullet));
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_paragraph_format_with_a_collapsed_caret_changes_the_caret_paragraph_at_once() => Session.Dispatch(() =>
    {
        var pane = new DeckNotesPane(new FakeTextCatalog(), Services(), 90, 220);
        var window = new Window { Content = pane };
        window.Show();
        try
        {
            pane.Box.Text = "uno\n";
            pane.Box.Focus();
            pane.Box.SelectionStart = pane.Box.SelectionEnd = 4;

            var formatter = new RichTextFormatter();
            pane.Field.Format((text, range) => formatter.ToggleBullets(text, range));

            Assert.True(pane.Field.Text.Paragraphs[^1].Bullet);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);
}
