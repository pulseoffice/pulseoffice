using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class WindowsVerifyFixTests
{
    private sealed class Content : StackPanel, IDialogContent
    {
        public Content() => Children.Add(new TextBox());

        public event EventHandler<object?>? Completed { add { } remove { } }
    }

    [Fact]
    public Task A_side_panel_page_takes_focus_so_escape_closes_it() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var page = new SidePanelDialogPage(new Content());
        var window = new Window { Content = page };
        window.Show();
        var finished = false;
        page.Finished += (_, _) => finished = true;

        page.FocusInside();
        Assert.True(page.IsKeyboardFocusWithin);
        var focused = (Control)TopLevel.GetTopLevel(page)!.FocusManager!.GetFocusedElement()!;
        focused.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });

        Assert.True(finished);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Arrow_keys_walk_the_gallery_tiles_by_row_and_column() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var tiles = Enumerable.Range(0, 4).Select(_ => new Button { Width = 50, Height = 30, Margin = default }).ToList<Control>();
        var grid = new WrapPanel { Width = 100 };
        foreach (var tile in tiles) grid.Children.Add(tile);
        var window = new Window { Content = grid, Width = 200, Height = 200 };
        window.Show();
        var keyboard = new TileKeyboard(grid, tiles);
        keyboard.Attach(0);

        Assert.Same(tiles[0], keyboard.Move(Key.Down));
        tiles[0].Focus();
        Assert.Same(tiles[1], keyboard.Move(Key.Right));
        Assert.Same(tiles[2], keyboard.Move(Key.Down));
        Assert.Same(tiles[3], keyboard.Move(Key.End));
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void A_menu_tooltip_names_the_button_once()
    {
        Assert.Equal("Conditional\nHighlight", MenuSlot.MenuTip("Conditional", ["Conditional", "Highlight", "Highlight"]));
    }

    [Fact]
    public Task Typed_digits_preview_before_commit() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new NumberBox(new NumberEntry(new NumericBounds(-100, 100), false, System.Globalization.CultureInfo.InvariantCulture), 0,
            DesignTokens.For(InterfaceDensity.Compact));
        var window = new Window { Content = box };
        window.Show();
        var typed = new List<double>();
        box.ValueTyped += (_, value) => typed.Add(value);
        var text = box.GetLogicalDescendants().OfType<TextBox>().First();

        text.Focus();
        text.Text = "25";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.NotEmpty(typed);
        Assert.All(typed, value => Assert.Equal(25d, value));
        window.Close();
    }, TestContext.Current.CancellationToken);
}
