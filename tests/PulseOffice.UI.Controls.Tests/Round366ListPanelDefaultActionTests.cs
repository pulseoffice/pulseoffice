using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round366ListPanelDefaultActionTests
{
    private sealed class Source : IListPanelSource
    {
        public List<string> Done { get; } = [];

        public string Name => "list";

        public string EmptyText => "empty";

        public IReadOnlyList<ListPanelAction> Actions => [new(ListPanelActions.Apply, "ui.check", "show")];

        public string? DefaultAction => ListPanelActions.Apply;

        public UndoStack? History => null;

        public IReadOnlyList<ListPanelRow> Rows() => [new ListPanelRow("One", "One", "one") { CanGoTo = true }];

        public Task ActAsync(string action, ListPanelRow? row, CancellationToken ct)
        {
            Done.Add(action);
            return Task.CompletedTask;
        }

        public void GoTo(ListPanelRow row) => Done.Add(ListPanelActions.GoTo);

        public event EventHandler? Changed { add { } remove { } }
    }

    [Fact]
    public Task A_double_click_runs_the_default_action_as_Enter_does() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var source = new Source();
        var panel = new ListPanel(source, new IconCatalog(), new TextCatalog(UiLanguage.English));
        var window = new Window { Width = 300, Height = 400, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        panel.List.SelectedIndex = 0;

        panel.List.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!));

        Assert.Equal([ListPanelActions.Apply], source.Done);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
