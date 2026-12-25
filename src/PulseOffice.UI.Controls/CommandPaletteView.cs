using PulseOffice.Foundation.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public abstract record CommandPaletteEntry;

public sealed record CommandPaletteHeader(string Title) : CommandPaletteEntry;

public sealed record CommandPaletteItem(CommandPresentation Presentation) : CommandPaletteEntry;

public sealed class CommandPaletteView : UserControl, IDialogContent, Text.ITextEditingCompanion
{
    private const int PageStep = 8;
    private const double IconSize = 16;

    private readonly Func<string, IReadOnlyList<CommandPaletteSection>> _sections;
    private readonly IIconCatalog? _icons;
    private readonly IGestureNotation _notation;
    private readonly TextBox _query;
    private readonly ListBox _results;
    private readonly TextBlock _empty;
    private readonly TextBlock _reason;
    private readonly List<CommandPaletteEntry> _entries = [];

    public CommandPaletteView(
        Func<string, IReadOnlyList<CommandPaletteSection>> sections,
        IIconCatalog? icons,
        IGestureNotation notation,
        string placeholder,
        string emptyText)
    {
        _sections = sections ?? throw new ArgumentNullException(nameof(sections));
        _notation = notation ?? throw new ArgumentNullException(nameof(notation));
        _icons = icons;

        _query = new TextBox
        {
            PlaceholderText = placeholder,
            VerticalContentAlignment = VerticalAlignment.Center,
            InnerLeftContent = SearchGlyph(),
        }
            .Sized(TextBox.FontSizeProperty, m => m.FontSize + 2)
            .Sized(TextBox.MinHeightProperty, m => m.ControlHeight + 8);
        AutomationProperties.SetName(_query, placeholder);

        _results = new ListBox
        {
            BorderThickness = default,
            Background = Brushes.Transparent,
            ItemTemplate = new FuncDataTemplate<CommandPaletteEntry>((entry, _) => entry is null ? new Border() : BuildEntry(entry)),
        }.Sized(ListBox.HeightProperty, m => 380 * m.DialogScale);
        _results.Classes.Add("palette");
        AutomationProperties.SetName(_results, placeholder);

        _empty = new TextBlock
        {
            Text = emptyText,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsVisible = false,
            IsHitTestVisible = false,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium * 3, 0, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _reason = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        AutomationProperties.SetLiveSetting(_reason, AutomationLiveSetting.Polite);

        var list = new Panel().Sized(Panel.HeightProperty, m => 380 * m.DialogScale);
        list.Children.Add(_results);
        list.Children.Add(_empty);

        var layout = new StackPanel().Sized(StackPanel.MinWidthProperty, m => m.Scaled(560)).Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        layout.Children.Add(_query);
        layout.Children.Add(list);
        layout.Children.Add(_reason);

        Content = layout;

        _query.TextChanged += (_, _) => Refresh();
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        _results.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left) Commit();
        };
        _results.SelectionChanged += (_, _) => SkipHeaderSelection();
        _results.ContainerPrepared += (_, e) =>
        {
            var header = e.Container.DataContext is CommandPaletteHeader;
            e.Container.Classes.Set("paletteHeader", header);
            e.Container.IsHitTestVisible = !header;
            e.Container.Focusable = !header;
        };

        Refresh();
    }

    public event EventHandler<object?>? Completed;

    public bool ShowsNoMatches => _empty.IsVisible;

    public IReadOnlyList<CommandPaletteEntry> Entries => _entries;

    public CommandPresentation? Selected =>
        _results.SelectedIndex is var index and >= 0 && index < _entries.Count && _entries[index] is CommandPaletteItem item
            ? item.Presentation
            : null;

    public string Query
    {
        get => _query.Text ?? string.Empty;
        set => _query.Text = value;
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        _query.Focus();
    }

    public string? Reason => _reason.IsVisible ? _reason.Text : null;

    private void Refresh()
    {
        _reason.IsVisible = false;
        _entries.Clear();

        foreach (var section in _sections(Query))
        {
            if (section.Items.Count == 0) continue;
            if (section.Title is { Length: > 0 } title) _entries.Add(new CommandPaletteHeader(title));
            _entries.AddRange(section.Items.Select(item => new CommandPaletteItem(item)));
        }

        _results.ItemsSource = null;
        _results.ItemsSource = _entries.ToList();

        _lastItem = -1;
        var first = _entries.FindIndex(entry => entry is CommandPaletteItem);
        _results.SelectedIndex = first;
        if (first >= 0) _results.ScrollIntoView(0);
        _empty.IsVisible = first < 0;
    }

    private Control BuildEntry(CommandPaletteEntry entry) => entry switch
    {
        CommandPaletteHeader header => BuildHeader(header),
        CommandPaletteItem item => BuildRow(item.Presentation),
        _ => new Border(),
    };

    private Control BuildHeader(CommandPaletteHeader header)
    {
        var text = new TextBlock
        {
            Text = HeadingCase.Capitals(header.Title),
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.6,
            IsHitTestVisible = false,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSize - 2)
            .Sized(TextBlock.MarginProperty, m => new Thickness(2, m.SpacingMedium, 0, 2))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        text.Classes.Add("paletteHeader");
        return text;
    }

    private Control BuildRow(CommandPresentation command)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
        }.Sized(Grid.MinHeightProperty, m => m.ControlHeight + 6);

        var glyph = Glyph(command.Command);
        Grid.SetColumn(glyph, 0);
        grid.Children.Add(glyph);

        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center }.Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingMedium, 0));
        text.Children.Add(new TextBlock
        {
            Text = command.Title.TrimEnd('…', '.', ' '),
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, command.IsAvailable ? Palette.Keys.TextPrimary : Palette.Keys.TextSecondary));

        var detail = command.Unavailable is { } reason && command.Path is { Length: > 0 } place ? $"{place} · {reason}" : command.Unavailable ?? command.Path;
        if (detail is { Length: > 0 } path)
            text.Children.Add(new TextBlock
            {
                Text = path,
                TextTrimming = TextTrimming.CharacterEllipsis,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSize - 2).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        if (Query.Length > 0 && command.Category is { Length: > 0 } category)
        {
            var chip = new Border
            {
                Padding = new Thickness(6, 1),
                CornerRadius = new CornerRadius(8),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = category }.Sized(TextBlock.FontSizeProperty, m => m.FontSize - 2)
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
            }.Sized(Border.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
            Grid.SetColumn(chip, 2);
            grid.Children.Add(chip);
        }

        if (command.Gesture is { Length: > 0 } gesture)
        {
            var caps = new KeyCapsView(gesture, _notation);
            Grid.SetColumn(caps, 3);
            grid.Children.Add(caps);
        }

        var name = command.Gesture is { Length: > 0 } shortcut
            ? $"{command.Title} ({_notation.Display(shortcut)})"
            : command.Title;
        if (!command.IsAvailable)
        {
            glyph.Opacity = 0.5;
            name = $"{name}, {command.Unavailable}";
        }

        AutomationProperties.SetName(grid, name);
        if (command.Description is { Length: > 0 } description)
        {
            AutomationProperties.SetHelpText(grid, description);
            ToolTip.SetTip(grid, description);
        }

        return grid;
    }

    private Control Glyph(CommandDefinition command)
    {
        var geometry = _icons is null
            ? null
            : (command.IconKey is { Length: > 0 } key ? _icons.Find(key) : null) ?? _icons.Find(command.Id.Value);

        if (geometry is null) return new Border().Sized(Border.WidthProperty, m => m.IconOf(IconSize) + 10).Sized(Border.HeightProperty, m => m.IconOf(IconSize) + 10);

        return new Border
        {
            VerticalAlignment = VerticalAlignment.Center,
            Child = new IconView(geometry, m => m.IconOf(IconSize)) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        }.Sized(Border.WidthProperty, m => m.IconOf(IconSize) + 10).Sized(Border.HeightProperty, m => m.IconOf(IconSize) + 10)
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
    }

    private Control SearchGlyph() =>
        _icons?.Find("ui.search") is { } geometry
            ? new Border
            {
                Child = new IconView(geometry, m => m.IconSize) { VerticalAlignment = VerticalAlignment.Center }
                    .Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
            }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, 0, 0, 0))
            : new Border();

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                Move(1);
                break;

            case Key.Up:
                Move(-1);
                break;

            case Key.PageDown:
                Move(PageStep);
                break;

            case Key.PageUp:
                Move(-PageStep);
                break;

            case Key.Enter:
                Commit();
                break;

            default:
                return;
        }

        e.Handled = true;
    }

    public void Move(int delta)
    {
        var items = Enumerable.Range(0, _entries.Count).Where(index => _entries[index] is CommandPaletteItem).ToList();
        if (items.Count == 0) return;

        var position = items.IndexOf(_results.SelectedIndex);
        var next = position < 0 ? 0 : Math.Clamp(position + delta, 0, items.Count - 1);
        Select(items[next]);
    }

    private void Select(int index)
    {
        _results.SelectedIndex = index;
        var reveal = index > 0 && _entries[index - 1] is CommandPaletteHeader ? index - 1 : index;
        _results.ScrollIntoView(reveal);
        _results.ScrollIntoView(index);
    }

    private int _lastItem = -1;

    private void SkipHeaderSelection()
    {
        var index = _results.SelectedIndex;
        if (index < 0 || index >= _entries.Count) return;

        if (_entries[index] is CommandPaletteItem)
        {
            _lastItem = index;
            return;
        }

        _results.SelectedIndex = _lastItem >= 0 && _lastItem < _entries.Count ? _lastItem : _entries.FindIndex(entry => entry is CommandPaletteItem);
    }

    public void Commit()
    {
        if ((Selected ?? _entries.OfType<CommandPaletteItem>().FirstOrDefault()?.Presentation) is not { } command) return;
        if (command.IsAvailable)
        {
            Completed?.Invoke(this, command.Command);
            return;
        }
        _reason.Text = $"{command.Title}: {command.Unavailable}";
        _reason.IsVisible = true;
    }
}
