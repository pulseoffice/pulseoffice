using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.UI.Controls.History;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class HistoryPanelTests
{
    private sealed class Timeline : IHistoryTimeline
    {
        public List<string> Steps { get; } = ["Typing", "Bold", "Delete"];
        public int Position { get; private set; } = 3;
        public IReadOnlyList<string> Done => Steps[..Position];
        public IReadOnlyList<string> Undone => Steps[Position..];
        public event EventHandler? Changed;

        public void GoTo(int doneCount)
        {
            Position = doneCount;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    [Fact]
    public Task Clicking_a_step_goes_back_to_it_and_later_steps_stay_redoable() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var timeline = new Timeline();
        var panel = new HistoryPanel(timeline, new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));
        var window = new Window { Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Original state", "Typing", "Bold", "Delete"], panel.Rows.Select(row => row.Title));
        Assert.True(panel.Rows[^1].IsCurrent);

        panel.Choose(1);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, timeline.Position);
        Assert.True(panel.Rows[1].IsCurrent);
        Assert.True(panel.Rows[2].IsUndone);
        window.Close();
    }, CancellationToken.None);
}
