using Avalonia;
using Avalonia.Controls;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class BatteryU1NarrowInspectorTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task The_motion_inspector_steps_aside_in_a_narrow_window() => Session.Dispatch(() =>
    {
        var inspector = new Border { Width = 240 };
        var columns = new DeckColumns(new Border { IsVisible = false }, new Border(), inspector, _ => { });
        columns.InspectorOpen = true;

        columns.Measure(new Size(700, 500));
        Assert.False(inspector.IsVisible);
        columns.Measure(new Size(1400, 500));
        Assert.True(inspector.IsVisible);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_motion_inspector_folds_when_a_side_panel_leaves_the_slide_too_little_room() => Session.Dispatch(() =>
    {
        var inspector = new Border { Width = 240 };
        var columns = new DeckColumns(new Border { Width = 210 }, new Border(), inspector, _ => { });
        columns.InspectorOpen = true;
        var side = new PulseOffice.UI.Controls.SidePanelView(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian));
        side.Register(new PulseOffice.UI.Controls.SidePanelPage("page", () => new Border()));
        DockPanel.SetDock(side, Dock.Right);
        var window = new Window { Width = 1270, Height = 600, Content = new DockPanel { Children = { side, columns } } };
        window.Show();
        window.UpdateLayout();
        Assert.True(inspector.IsVisible);

        side.Show("page");
        window.UpdateLayout();
        Assert.False(inspector.IsVisible);

        side.Close();
        window.UpdateLayout();
        Assert.True(inspector.IsVisible);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Beside_a_side_panel_the_slide_keeps_a_comfortable_width_while_the_inspector_shows() => Session.Dispatch(() =>
    {
        var inspector = new Border { Width = 240 };
        var stage = new Border();
        var rail = new Border { Width = 260 };
        var columns = new DeckColumns(rail, stage, inspector, room => rail.Width = Math.Clamp(room, DeckPaneSettings.NarrowestPane, 260));
        columns.InspectorOpen = true;
        var side = new PulseOffice.UI.Controls.SidePanelView(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian));
        side.Register(new PulseOffice.UI.Controls.SidePanelPage("page", () => new Border()));
        DockPanel.SetDock(side, Dock.Right);
        var window = new Window { Width = 1400, Height = 600, Content = new DockPanel { Children = { side, columns } } };
        window.Show();
        side.Show("page");
        window.UpdateLayout();
        window.UpdateLayout();

        Assert.True(inspector.IsVisible);
        Assert.True(stage.Bounds.Width >= DeckColumns.ComfortableStageBesideInspector, $"stage {stage.Bounds.Width}");
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
