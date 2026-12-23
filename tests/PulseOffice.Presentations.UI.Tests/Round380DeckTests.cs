using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Editing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round380DeckTests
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
    public Task The_notes_pane_announces_focus_and_selection_changes_so_the_ribbon_state_follows() => Session.Dispatch(() =>
    {
        var pane = new DeckNotesPane(new FakeTextCatalog(), Services(), 90, 220);
        var announced = 0;
        pane.Engaged += (_, _) => announced++;
        var window = new Window { Content = pane };
        window.Show();
        try
        {
            pane.Box.Text = "notes";
            pane.Box.Focus();
            Dispatcher.UIThread.RunJobs();
            var focused = announced;
            Assert.True(focused > 0);

            pane.Box.SelectionStart = 0;
            pane.Box.SelectionEnd = 3;
            Assert.True(announced > focused);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);
}
