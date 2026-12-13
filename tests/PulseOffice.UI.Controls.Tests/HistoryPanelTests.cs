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
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var panel = new HistoryPanel(timeline, texts, new HistoryStepNames(texts));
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

    [Fact]
    public Task Consecutive_typing_is_one_row_and_choosing_it_lands_after_the_whole_run() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var timeline = new Timeline();
        timeline.Steps.Clear();
        timeline.Steps.AddRange(["typing", "typing", "split-paragraph"]);
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian);
        var panel = new HistoryPanel(timeline, texts, new HistoryStepNames(texts));

        Assert.Equal(["Scrittura", "Nuovo paragrafo"], panel.Rows.Skip(1).Select(row => row.Title));
        Assert.Equal(2, panel.Rows[1].DoneCount);
    }, CancellationToken.None);

    [Fact]
    public void Every_step_identifier_in_the_sources_has_a_readable_name()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "PulseOffice.slnx"))) root = Path.GetDirectoryName(root)!;
        var literal = new System.Text.RegularExpressions.Regex("(?:BeginTransaction\\(|EditRecorder\\([A-Za-z.]+, )\"([a-z-]+)\"");
        var names = new HistoryStepNames(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));
        var raw = new[] { "PulseOffice.Documents", "PulseOffice.Documents.UI", "PulseOffice.Presentations.UI", "PulseOffice.Sheets.UI" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, "src", project), "*.cs", SearchOption.AllDirectories))
            .SelectMany(file => literal.Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .Distinct()
            .Where(step => !names.IsNamed(step))
            .ToList();

        Assert.Empty(raw);
    }
}
