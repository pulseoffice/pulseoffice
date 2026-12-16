using Avalonia.Controls;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SidePanelDialogsTests
{
    private sealed class Host : ISidePanelHost
    {
        public List<SidePanelPage> Registered { get; } = [];

        public bool IsOpen { get; private set; }

        public IReadOnlyList<string> Pages => [.. Registered.Select(page => page.Key)];

        public event EventHandler? Changed;

        public void Register(SidePanelPage page) => Registered.Add(page);

        public void Unregister(string key) => Registered.RemoveAll(page => page.Key == key);

        public void Show(string key)
        {
            IsOpen = true;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Toggle() => IsOpen = !IsOpen;

        public void Close() => IsOpen = false;
    }

    private sealed class Content : UserControl, PulseOffice.UI.Controls.Services.IDialogContent
    {
        public event EventHandler<object?>? Completed;

        public void Finish(object? value) => Completed?.Invoke(this, value);
    }

    [Fact]
    public Task The_content_answer_closes_the_panel_and_removes_its_page() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var host = new Host();
        var content = new Content();
        var shown = new SidePanelDialogs(host).ShowAsync<string>("page", content, CancellationToken.None);

        Assert.True(host.IsOpen);
        Assert.IsType<SidePanelDialogPage>(Assert.Single(host.Registered).Build());
        content.Finish("done");

        Assert.Equal("done", await shown);
        Assert.Empty(host.Registered);
        Assert.False(host.IsOpen);
    }, CancellationToken.None);

    [Fact]
    public Task Cancelling_answers_nothing_and_removes_the_page() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var host = new Host();
        using var cancel = new CancellationTokenSource();
        var shown = new SidePanelDialogs(host).ShowAsync<string>("page", new Content(), cancel.Token);

        await cancel.CancelAsync();

        Assert.Null(await shown);
        Assert.Empty(host.Registered);
    }, CancellationToken.None);
}
