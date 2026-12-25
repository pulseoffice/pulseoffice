using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Languages;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class InterfaceDirectionTests
{
    private static Window Shown(Control content, FlowDirection direction)
    {
        var window = new Window { Width = 400, Height = 120, FlowDirection = direction, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Theory]
    [InlineData("ar", FlowDirection.RightToLeft)]
    [InlineData("he", FlowDirection.RightToLeft)]
    [InlineData("fa", FlowDirection.RightToLeft)]
    [InlineData("ur", FlowDirection.RightToLeft)]
    [InlineData("ckb", FlowDirection.RightToLeft)]
    [InlineData("it", FlowDirection.LeftToRight)]
    public Task The_language_table_gives_the_direction(string language, FlowDirection expected) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var direction = new InterfaceDirection(Application.Current!, LanguageTable.Shared);
        try
        {
            direction.Use(language);
            Assert.Equal(expected, direction.Current);
            Assert.Equal(expected, Application.Current!.Resources[InterfaceDirection.ResourceKey]);
        }
        finally
        {
            Application.Current!.Resources.Remove(InterfaceDirection.ResourceKey);
        }
    }, CancellationToken.None);

    [Fact]
    public void Every_mirrored_icon_exists_and_keeps_its_drawing()
    {
        var catalog = new CompositeIconCatalog([new IconCatalog(), .. typeof(IconCatalog).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(DictionaryIconCatalog)) && type.GetConstructor(Type.EmptyTypes) is not null)
            .Select(type => (IIconCatalog)Activator.CreateInstance(type)!)]);

        Assert.All(MirroredIcons.Keys, key => Assert.True(catalog.Find(key) is { Mirrors: true }, key));
        Assert.All(catalog.Keys.Except(MirroredIcons.Keys), key => Assert.False(catalog.Find(key)!.Mirrors, key));
    }

    [Fact]
    public Task Arrow_keys_follow_what_is_seen() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        using var keys = new InterfaceArrowKeys().Attach();
        var mirrored = new PageTabStrip(["one", "two", "three"]);
        var straight = new PageTabStrip(["one", "two", "three"]).KeepsLeftToRight();
        var typing = new TextBox { Text = "abc" };
        var seen = new List<Key>();
        typing.AddHandler(InputElement.KeyDownEvent, (_, e) => seen.Add(e.Key), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var window = Shown(new StackPanel { Children = { mirrored, straight, typing } }, FlowDirection.RightToLeft);
        try
        {
            mirrored.Focus();
            window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
            Assert.Equal(1, mirrored.Selected);
            window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
            Assert.Equal(0, mirrored.Selected);

            straight.Focus();
            window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
            Assert.Equal(1, straight.Selected);

            typing.Focus();
            window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
            Assert.Equal([Key.Left], seen);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Theory]
    [InlineData(FlowDirection.LeftToRight, 30)]
    [InlineData(FlowDirection.RightToLeft, -30)]
    public Task A_grip_follows_the_pointer(FlowDirection direction, double expected) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var width = 0d;
        var grip = new PaneGrip("grip", () => width, value => width = value, () => { }) { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };
        var window = Shown(grip, direction);
        try
        {
            var from = grip.TranslatePoint(new Point(3, 20), window)!.Value;
            window.MouseDown(from, MouseButton.Left);
            window.MouseMove(from + new Point(30, 0));
            window.MouseUp(from + new Point(30, 0), MouseButton.Left);
            Assert.Equal(expected, width);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
