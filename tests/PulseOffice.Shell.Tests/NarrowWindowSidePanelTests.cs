using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class NarrowWindowSidePanelTests
{
    private sealed class Panel : ISidePanelHost
    {
        public bool IsOpen { get; set; }

        public IReadOnlyList<string> Pages => [];

        public event EventHandler? Changed;

        public void Register(SidePanelPage page) { }

        public void Unregister(string key) { }

        public void Show(string key) => IsOpen = true;

        public void Toggle()
        {
            IsOpen = !IsOpen;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Close() => IsOpen = false;
    }

    [Fact]
    public void Deck_parks_an_open_panel_while_narrow_and_brings_it_back_when_wide()
    {
        var panel = new Panel { IsOpen = true };
        var policy = new NarrowWindowSidePanel(panel);
        policy.ModuleShown(ModuleKind.Presentations);

        policy.Resized(1000);
        Assert.False(panel.IsOpen);

        policy.Resized(1400);
        Assert.True(panel.IsOpen);
    }

    [Fact]
    public void A_panel_closed_by_the_user_stays_closed_and_other_modules_keep_theirs()
    {
        var panel = new Panel();
        var policy = new NarrowWindowSidePanel(panel);
        policy.ModuleShown(ModuleKind.Presentations);
        policy.Resized(1000);
        policy.Resized(1400);
        Assert.False(panel.IsOpen);

        panel.IsOpen = true;
        policy.ModuleShown(ModuleKind.Sheets);
        policy.Resized(900);
        Assert.True(panel.IsOpen);
    }
}
