using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell.Surfaces;

public sealed class MenuDrawerView : UserControl, IDialogContent, IDialogInitialFocus
{
    private const double SwipeDistance = 64;

    private readonly IReadOnlyList<MenuEntry> _menus;
    private readonly Func<string, IReadOnlyList<CommandPaletteSection>> _search;
    private readonly IIconCatalog _icons;
    private readonly ITextCatalog _texts;
    private readonly TextBox _query;
    private readonly StackPanel _rows = new();
    private readonly TextBlock _empty;
    private Point? _pressedAt;

    public MenuDrawerView(
        IReadOnlyList<MenuEntry> menus,
        Func<string, IReadOnlyList<CommandPaletteSection>> search,
        IIconCatalog icons,
        ITextCatalog texts)
    {
        _menus = menus ?? throw new ArgumentNullException(nameof(menus));
        _search = search ?? throw new ArgumentNullException(nameof(search));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _query = new TextBox
        {
            PlaceholderText = texts["palette.placeholder"],
            VerticalContentAlignment = VerticalAlignment.Center,
            InnerLeftContent = Icon("ui.search", Palette.Keys.TextSecondary),
        }
            .Sized(TextBox.MinHeightProperty, m => m.DrawerRowHeight)
            .Sized(TextBox.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingMedium));
        AutomationProperties.SetName(_query, texts["palette.placeholder"]);
        DockPanel.SetDock(_query, Dock.Top);

        _empty = new TextBlock { Text = texts["palette.empty"], IsVisible = false, TextWrapping = TextWrapping.Wrap }
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _rows.Children.Add(_empty);

        AutomationProperties.SetName(_rows, texts["menuDrawer.title"]);

        Content = new DockPanel
        {
            LastChildFill = true,
            Children =
            {
                _query,
                new ScrollViewer
                {
                    Content = _rows,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                },
            },
        };

        Background = Brushes.Transparent;
        _query.TextChanged += (_, _) => Refresh();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, e) => _pressedAt = e.GetPosition(this), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => _pressedAt = null, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);

        Refresh();
    }

    public event EventHandler<object?>? Completed;

    public InputElement? InitialFocus => _query;

    public string Query
    {
        get => _query.Text ?? string.Empty;
        set => _query.Text = value;
    }

    public IReadOnlyList<Button> VisibleRows =>
        [.. _rows.GetVisualDescendants().OfType<Button>().Where(row => row.IsEffectivelyVisible && row.Tag is DrawerRow)];

    public bool ShowsNoMatches => _empty.IsVisible;

    public void Choose(CommandDefinition command) => Completed?.Invoke(this, command);

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedAt is not { } start) return;
        var travelled = e.GetPosition(this) - start;
        if (travelled.X > -SwipeDistance || Math.Abs(travelled.Y) > Math.Abs(travelled.X)) return;
        _pressedAt = null;
        Completed?.Invoke(this, null);
    }

    private void Refresh()
    {
        _rows.Children.Clear();
        _rows.Children.Add(_empty);
        var query = Query.Trim();
        if (query.Length == 0)
        {
            _empty.IsVisible = false;
            foreach (var menu in _menus) _rows.Children.Add(Group(menu, 0));
            return;
        }

        var sections = _search(query).Where(section => section.Items.Count > 0).ToList();
        _empty.IsVisible = sections.Count == 0;
        foreach (var section in sections)
        {
            if (section.Title is { Length: > 0 } title) _rows.Children.Add(SectionTitle(title, 0));
            foreach (var item in section.Items)
                _rows.Children.Add(Leaf(item.Command, item.Title, item.Gesture, item.IsAvailable, null, item.Path ?? item.Unavailable, 0));
        }
    }

    private Control Group(MenuEntry entry, int depth)
    {
        var children = new StackPanel { IsVisible = false };
        var header = Row(entry.Title, null, null, depth, chevron: true);
        header.Classes.Add("menuDrawerGroup");
        header.IsEnabled = entry.IsEnabled;
        var state = new DrawerRow(header, children, entry, depth);
        header.Tag = state;
        header.Click += (_, _) => Toggle(state);
        return new StackPanel { Children = { header, children } };
    }

    private void Toggle(DrawerRow row) => Expand(row, row.Children is { IsVisible: false });

    private void Expand(DrawerRow row, bool expanded)
    {
        if (row.Entry is not { IsGroup: true } entry || row.Children is not { } children) return;
        if (expanded && children.Children.Count == 0) Fill(children, entry.Blocks, row.Depth + 1);
        children.IsVisible = expanded;
        row.Button.Classes.Set("expanded", expanded);
        if (row.Button.Content is Grid { Children: [.., IconView chevron] })
            chevron.RenderTransform = expanded ? new RotateTransform(90) : null;
        AutomationProperties.SetItemStatus(row.Button, expanded ? "expanded" : "collapsed");
    }

    private static TextBlock SectionTitle(string title, int depth) =>
        new TextBlock { Text = HeadingCase.Capitals(title), TextWrapping = TextWrapping.Wrap, Classes = { "menuDrawerSection" } }.Spaced()
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.MarginProperty, m => new Thickness(Indent(m, depth) + m.SpacingMedium, m.SpacingSmall, 0, m.SpacingSmall))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private void Fill(StackPanel host, IReadOnlyList<MenuBlock> blocks, int depth)
    {
        foreach (var block in blocks)
        {
            if (host.Children.Count > 0)
                host.Children.Add(new Border { Height = 1 }
                    .Sized(Border.MarginProperty, m => new Thickness(Indent(m, depth), m.SpacingSmall, 0, m.SpacingSmall))
                    .Themed(Border.BackgroundProperty, Palette.Keys.Border));
            if (block.Title is { Length: > 0 } title) host.Children.Add(SectionTitle(title, depth));
            foreach (var entry in block.Entries)
                host.Children.Add(entry.Command is { } command
                    ? Leaf(command, entry.Title, entry.Gesture, entry.IsEnabled, entry.IsChecked, null, depth)
                    : Group(entry, depth));
        }
    }

    private Button Leaf(CommandDefinition command, string title, string? gesture, bool enabled, bool? isChecked, string? detail, int depth)
    {
        var row = Row(title, command, isChecked, depth, chevron: false, gesture, detail);
        row.IsEnabled = enabled;
        row.Tag = new DrawerRow(row, null, null, depth);
        if (isChecked == true) AutomationProperties.SetItemStatus(row, _texts["menuDrawer.selected"]);
        row.Click += (_, _) => Choose(command);
        return row;
    }

    public const int ShortcutBelowFromDepth = 2;

    private Button Row(string title, CommandDefinition? command, bool? isChecked, int depth, bool chevron, string? gesture = null, string? detail = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };
        var leading = isChecked == true ? Icon("ui.check", Palette.Keys.TextPrimary) : Glyph(command);
        leading.Sized(WidthProperty, m => m.IconSize).VerticalAlignment = VerticalAlignment.Center;
        leading.IsVisible = depth > 0 || command is not null;
        grid.Children.Add(leading);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center }.Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingMedium, 0));
        var caption = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Words(title);
        caption.FontWeight = depth == 0 && chevron ? FontWeight.SemiBold : FontWeight.Normal;
        text.Children.Add(caption.Sized(TextBlock.FontSizeProperty, m => m.FontSize));
        if (detail is { Length: > 0 })
            text.Children.Add(new TextBlock { Text = detail, TextTrimming = TextTrimming.CharacterEllipsis }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        if (PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Parse(gesture)?.Display() is { Length: > 0 } shown)
        {
            var keys = new TextBlock { Text = shown, VerticalAlignment = VerticalAlignment.Center }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            if (depth >= ShortcutBelowFromDepth) text.Children.Add(keys);
            else
            {
                Grid.SetColumn(keys, 2);
                grid.Children.Add(keys);
            }
        }

        if (chevron)
        {
            var glyph = Icon("ui.chevronRight", Palette.Keys.TextSecondary);
            glyph.RenderTransformOrigin = RelativePoint.Center;
            Grid.SetColumn(glyph, 3);
            grid.Children.Add(glyph);
        }

        var button = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = default,
        }
            .Sized(Button.MinHeightProperty, m => m.DrawerRowHeight)
            .Sized(Button.PaddingProperty, m => new Thickness(Indent(m, depth) + m.SpacingMedium, m.SpacingSmall / 2, m.SpacingMedium, m.SpacingSmall / 2))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.Classes.Add("menuDrawerRow");
        AutomationProperties.SetName(button, title);
        if (chevron) AutomationProperties.SetItemStatus(button, "collapsed");
        return button;
    }

    private Control Glyph(CommandDefinition? command)
    {
        var geometry = command is null ? null
            : (command.IconKey is { Length: > 0 } key ? _icons.Find(key) : null) ?? _icons.Find(command.Id.Value);
        return geometry is null
            ? new Border()
            : new IconView(geometry, m => m.IconSize).Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary);
    }

    private static double Indent(DesignTokens.Metrics metrics, int depth) => depth * metrics.SpacingLarge;

    private Control Icon(string key, string brush) =>
        _icons.Find(key) is { } geometry
            ? new IconView(geometry, m => m.IconSize) { VerticalAlignment = VerticalAlignment.Center }.Themed(IconView.ForegroundProperty, brush)
            : new Border();

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None) return;
        var rows = VisibleRows.Where(row => row.IsEffectivelyEnabled).ToList();
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Button;
        var at = focused is null ? -1 : IndexOf(rows, focused);
        switch (e.Key)
        {
            case Key.Down when rows.Count > 0:
                Focus(rows, at < 0 ? 0 : Math.Min(at + 1, rows.Count - 1));
                break;
            case Key.Up when at > 0:
                Focus(rows, at - 1);
                break;
            case Key.Up when at == 0:
                _query.Focus(NavigationMethod.Directional);
                break;
            case Key.Enter when at < 0 && Query.Length > 0 && rows.FirstOrDefault(row => ((DrawerRow)row.Tag!).Entry is null) is { } first:
                first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
            case Key.Right when focused?.Tag is DrawerRow { Entry: not null } group:
                if (group.Children!.IsVisible) Focus(rows, Math.Min(at + 1, rows.Count - 1));
                else Expand(group, true);
                break;
            case Key.Left when focused?.Tag is DrawerRow row:
                if (row is { Entry: not null, Children.IsVisible: true }) Expand(row, false);
                else if (ParentRow(rows, at, row.Depth) is { } parent)
                {
                    Expand((DrawerRow)parent.Tag!, false);
                    parent.Focus(NavigationMethod.Directional);
                }
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private static int IndexOf(IReadOnlyList<Button> rows, Button focused)
    {
        for (var index = 0; index < rows.Count; index++)
            if (ReferenceEquals(rows[index], focused)) return index;
        return -1;
    }

    private static Button? ParentRow(IReadOnlyList<Button> rows, int at, int depth)
    {
        for (var index = at - 1; index >= 0; index--)
            if (rows[index].Tag is DrawerRow { Entry: not null } row && row.Depth < depth) return rows[index];
        return null;
    }

    private static void Focus(IReadOnlyList<Button> rows, int index)
    {
        rows[index].Focus(NavigationMethod.Directional);
        rows[index].BringIntoView();
    }

    private sealed record DrawerRow(Button Button, StackPanel? Children, MenuEntry? Entry, int Depth);
}
