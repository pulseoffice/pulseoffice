using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using PulseOffice.UI.Controls.Tables;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class TableEditingInPlaceTests
{
    private sealed class TableTarget : ITableFormatTarget
    {
        public string Identity => "table";

        public object State => Table;

        public EmbeddedObject? Content => null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) { }

        public TableFormatValues Table { get; private set; } = new()
        {
            RowHeight = 1,
            RowHeightAtLeast = true,
            ColumnWidth = 3,
            Padding = new TableCellPadding(5, 5, 1, 1),
            Direction = 0,
            DirectionKeys = ["a", "b"],
        };

        public List<(bool Rows, int Count, bool After)> Inserted { get; } = [];

        public void ChangeTable(string field, TableFormatValues values) => Table = values;

        public void Insert(bool rows, int count, bool after) => Inserted.Add((rows, count, after));
    }

    private static readonly TextCatalog Texts = new(UiLanguage.English);

    [Fact]
    public void A_table_target_gets_the_size_and_insert_sections_and_other_targets_none()
    {
        var sections = new TableFormatSections(Texts);

        Assert.Equal([TableFormatSections.SizeKey, TableFormatSections.InsertKey], sections.Sections(new TableTarget()).Select(section => section.Key));
        Assert.Empty(sections.Sections(new FormatPanelFrameworkTestsTarget()));
    }

    [Fact]
    public Task Typing_a_row_height_changes_the_table_at_once() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new TableTarget();
        var section = new TableFormatSections(Texts).Sections(target).First().Build();
        new Window { Content = section }.Show();
        Dispatcher.UIThread.RunJobs();
        var height = section.GetLogicalDescendants().OfType<NumberBox>().First();

        height.GetLogicalDescendants().OfType<TextBox>().First().Text = 2.5.ToString(System.Globalization.CultureInfo.CurrentCulture);
        height.Read();

        Assert.Equal(2.5, target.Table.RowHeight!.Value, 6);
        Assert.Equal(3, target.Table.ColumnWidth);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_insert_buttons_insert_the_chosen_count_on_the_chosen_side() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new TableTarget();
        var section = new TableFormatSections(Texts).Sections(target).Last().Build();
        new Window { Content = section }.Show();
        Dispatcher.UIThread.RunJobs();
        var count = section.GetLogicalDescendants().OfType<NumberBox>().Single();
        count.GetLogicalDescendants().OfType<TextBox>().First().Text = "3";
        count.Read();

        var buttons = section.GetLogicalDescendants().OfType<Button>().Where(button => button.Parent is StackPanel { Orientation: Avalonia.Layout.Orientation.Horizontal }).ToList();
        foreach (var button in buttons) button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        Assert.Equal([(true, 3, false), (true, 3, true), (false, 3, false), (false, 3, true)], target.Inserted);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Size_handles_follow_the_grid_and_resize_by_key_once_per_press() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var chrome = new TableEdgeChrome(Texts);
        var resized = new List<(string Kind, int Index, double Size)>();
        var host = new Border { Width = 200, Height = 100 };
        new Window { Content = host }.Show();
        Dispatcher.UIThread.RunJobs();
        var grid = new TableEdgeGrid([new TableEdgeLine(0, 60, 50)], [new TableEdgeLine(0, 30, 20), new TableEdgeLine(1, 50, 20)]);

        chrome.Show(host, new Rect(10, 10, 100, 40), new TableEdgeActions(() => { }, () => { })
        {
            Grid = grid,
            ResizeColumn = (index, size) => resized.Add(("column", index, size)),
            ResizeRow = (index, size) => resized.Add(("row", index, size)),
        });
        chrome.SizeHandles[0].RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Right });
        chrome.SizeHandles[2].RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Up });
        chrome.ResizeRow(0, 0);

        Assert.Equal(3, chrome.SizeHandles.Count);
        Assert.True(chrome.Grid.Same(grid));
        Assert.Equal([("column", 0, 54.0), ("row", 1, 16.0)], resized);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_mouse_drag_on_an_inner_edge_resizes_and_never_reaches_the_canvas_below() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var chrome = new TableEdgeChrome(Texts);
        var resized = new List<(int Index, double Size)>();
        var pressed = 0;
        var host = new Border { Width = 200, Height = 100, Background = Avalonia.Media.Brushes.White };
        host.PointerPressed += (_, _) => pressed++;
        var window = new Window { Content = host, Width = 200, Height = 100 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        chrome.Show(host, new Rect(10, 10, 100, 40), new TableEdgeActions(() => { }, () => { })
        {
            Grid = new TableEdgeGrid([new TableEdgeLine(0, 60, 50)], []),
            ResizeColumn = (index, size) => resized.Add((index, size)),
        });
        Dispatcher.UIThread.RunJobs();
        var edge = host.TranslatePoint(new Point(60, 30), window)!.Value;
        window.MouseMove(edge);
        window.MouseDown(edge, Avalonia.Input.MouseButton.Left);
        window.MouseMove(edge + new Point(20, 0));
        window.MouseUp(edge + new Point(20, 0), Avalonia.Input.MouseButton.Left);

        Assert.Equal(0, pressed);
        Assert.Equal([(0, 70.0)], resized);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_edge_buttons_run_the_actions_they_were_shown_with_and_nothing_once_hidden() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var chrome = new TableEdgeChrome(Texts);
        var rows = 0;
        var columns = 0;
        var host = new Border { Width = 200, Height = 100 };
        new Window { Content = host }.Show();
        Dispatcher.UIThread.RunJobs();

        chrome.Show(host, new Rect(10, 10, 100, 40), new TableEdgeActions(() => rows++, () => columns++));
        chrome.AddRow();
        chrome.AddColumn();
        chrome.AddColumn();

        Assert.True(chrome.IsShown);
        Assert.Equal(new Point(10 - TableEdgeChrome.Gap - TableEdgeChrome.ButtonSize, 50 - TableEdgeChrome.ButtonSize / 2), chrome.RowButton);
        Assert.Equal(new Point(110 + TableEdgeChrome.Gap, 30 - TableEdgeChrome.ButtonSize / 2), chrome.ColumnButton);
        Assert.Equal((1, 2), (rows, columns));
        chrome.Hide();
        Assert.False(chrome.IsShown);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Every_table_style_preset_is_a_ribbon_choice_found_back_by_its_key()
    {
        var presets = new TableStylePresets();
        var choices = new TableStyleChoices(presets, Texts);

        Assert.Equal(presets.All.Select(look => look.Key), choices.Choices().Select(choice => choice.Key));
        Assert.Same(presets.All[1], choices.Find(presets.All[1].Key));
        Assert.Null(choices.Find(null));
        Assert.Null(choices.Find(3));
    }

    private sealed class FormatPanelFrameworkTestsTarget : IFormatTarget
    {
        public string Identity => "other";

        public object State => Identity;

        public EmbeddedObject? Content => null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) { }
    }
}
