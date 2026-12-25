using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed record CustomShowsResult(IReadOnlyList<CustomShow> Shows, CustomShow? Present);

public sealed class CustomShowsView : UserControl, IDialogContent
{
    private sealed class WorkingShow
    {
        public required string Name { get; set; }

        public required IReadOnlyList<string> Ids { get; set; }

        public CustomShow ToShow() => new(Name, [.. Ids]);
    }

    private sealed class SlideRow : Button
    {
        private readonly Border _highlight;

        public SlideRow(string slideId, Control line, Border highlight)
        {
            SlideId = slideId;
            _highlight = highlight;
            Content = new Panel { Children = { highlight, line } };
        }

        protected override Type StyleKeyOverride => typeof(Button);

        public string SlideId { get; }

        public void Mark(bool selected) => _highlight.IsVisible = selected;
    }

    public event EventHandler<object?>? Completed;

    private readonly ICustomShowNaming _naming;

    private readonly Presentation _deck;
    private readonly ITextCatalog _texts;

    private readonly List<WorkingShow> _shows;
    private readonly ListBox _showList = new();
    private readonly TextBox _nameBox;
    private readonly StackPanel _slidePanel = new() { Spacing = 2 };
    private readonly StackPanel _deckPanel = new() { Spacing = 2 };
    private readonly Canvas _dropLayer = new() { IsHitTestVisible = false };
    private readonly Border _dropMarker = new() { Height = 2, IsVisible = false };
    private readonly Motion.IDeckSlidePictures _pictures;
    private readonly Dictionary<string, Slide> _slidesById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _numbers = new(StringComparer.Ordinal);
    private readonly ICustomShowEditing _editing;
    private (bool FromDeck, int Index)? _drag;
    private Point _dragOrigin;
    private bool _dragging;
    private int _deckSelected = -1;
    private int _showSelected = -1;
    private readonly Panel _editorHost = new();
    private readonly TextBlock _empty;

    private WorkingShow? _current;
    private readonly List<Button> _showButtons = [];

    public IReadOnlyList<Button> ShowButtons => _showButtons;

    public CustomShowsView(
        Presentation deck, ITextCatalog texts, Motion.IDeckSlidePictures pictures, ICustomShowEditing editing, ICustomShowNaming? naming = null)
    {
        _deck = deck ?? throw new ArgumentNullException(nameof(deck));
        for (var index = 0; index < deck.Slides.Count; index++)
            if (_slidesById.TryAdd(deck.Slides[index].Id, deck.Slides[index])) _numbers[deck.Slides[index].Id] = index + 1;
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
        _editing = editing ?? throw new ArgumentNullException(nameof(editing));
        _dropMarker.Themed(Border.BackgroundProperty, "PulseAccent");
        _dropLayer.Children.Add(_dropMarker);
        _texts = texts;
        _naming = naming ?? new CustomShowNaming();

        _shows = deck.CustomShows.Select(FromShow).ToList();

        _nameBox = new TextBox { PlaceholderText = texts["deck.customShows.name"] }.Sized(TextBox.FontSizeProperty, m => m.FontSize);
        _nameBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty && _current is not null)
            {
                _current.Name = _nameBox.Text ?? string.Empty;
                RefreshList();
            }
        };

        _empty = new TextBlock
        {
            Text = texts["deck.customShows.empty"],
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _showList.SelectionChanged += (_, _) =>
        {
            if (!_refreshing) SelectShow(_showList.SelectedIndex);
        };

        Content = BuildBody();
        BuildDeckRows();
        RefreshList();
        SelectShow(_shows.Count > 0 ? 0 : -1);
    }

    private Control BuildBody()
    {
        var newButton = TextButton(_texts["deck.customShows.new"], AddShow);
        var copyButton = TextButton(_texts["deck.customShows.copy"], CopyShow);
        var deleteButton = TextButton(_texts["deck.customShows.delete"], DeleteShow);
        var presentButton = TextButton(_texts["deck.customShows.present"], PresentShow);
        _showButtons.AddRange([copyButton, deleteButton, presentButton]);

        var leftButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { newButton, copyButton, deleteButton },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto") }.Sized(Grid.WidthProperty, m => 260 * m.DialogScale);
        var title = SectionLabel(_texts["deck.customShows.list"]);
        Grid.SetRow(title, 0);
        var list = new PulseOffice.UI.Controls.Panels.PanelListFrame(_showList).Sized(PulseOffice.UI.Controls.Panels.PanelListFrame.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));
        Grid.SetRow(list, 1);
        Grid.SetRow(leftButtons, 2);
        Grid.SetRow(presentButton, 3);
        presentButton.Sized(Button.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        presentButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        left.Children.Add(title);
        left.Children.Add(list);
        left.Children.Add(leftButtons);
        left.Children.Add(presentButton);

        _editorHost.Children.Add(_empty);
        _editorHost.Children.Add(BuildEditor());

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(left, 0);
        left.Sized(Grid.MarginProperty, m => new Thickness(0, 0, m.SpacingLarge, 0));
        Grid.SetColumn(_editorHost, 1);
        grid.Children.Add(left);
        grid.Children.Add(_editorHost);
        return new PulseOffice.UI.Controls.Dialogs.PreferredHeight(grid, 360);
    }

    public IReadOnlyList<string> CurrentIds => _current?.Ids ?? [];

    public void AddToShow(int deckIndex, int at)
    {
        if (_current is null || deckIndex < 0 || deckIndex >= _deck.Slides.Count) return;
        _current.Ids = _editing.Insert(_current.Ids, [_deck.Slides[deckIndex].Id], at);
        _showSelected = Math.Clamp(at, 0, _current.Ids.Count - 1);
        RebuildShowRows();
    }

    public void MoveInShow(int from, int to)
    {
        if (_current is null) return;
        _current.Ids = _editing.Move(_current.Ids, from, to);
        _showSelected = Math.Clamp(to > from ? to - 1 : to, 0, Math.Max(0, _current.Ids.Count - 1));
        RebuildShowRows();
    }

    public void MoveSelectedInShow(int step)
    {
        if (_current is null || _showSelected < 0 || _showSelected >= _current.Ids.Count) return;
        var target = _showSelected + step;
        if (step == 0 || target < 0 || target >= _current.Ids.Count) return;
        MoveInShow(_showSelected, step > 0 ? target + 1 : target);
        if (_showSelected >= 0 && _showSelected < _slidePanel.Children.Count) _slidePanel.Children[_showSelected].Focus();
    }

    private void OnShowKey(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.KeyModifiers != Avalonia.Input.KeyModifiers.Alt || e.Key is not (Avalonia.Input.Key.Up or Avalonia.Input.Key.Down)) return;
        MoveSelectedInShow(e.Key == Avalonia.Input.Key.Up ? -1 : 1);
        e.Handled = true;
    }

    public void RemoveFromShow(int index)
    {
        if (_current is null) return;
        _current.Ids = _editing.RemoveAt(_current.Ids, index);
        _showSelected = Math.Min(index, _current.Ids.Count - 1);
        RebuildShowRows();
    }

    private Control BuildEditor()
    {
        var editor = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        var nameLabel = SectionLabel(_texts["deck.customShows.name"]);
        Grid.SetRow(nameLabel, 0);
        Grid.SetRow(_nameBox, 1);
        _nameBox.Sized(TextBox.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingMedium));

        var add = TextButton(_texts["deck.customShows.add"], () => AddToShow(_deckSelected, _current?.Ids.Count ?? 0));
        var remove = TextButton(_texts["deck.customShows.remove"], () => RemoveFromShow(_showSelected));
        var up = TextButton(_texts["deck.customShows.moveUp"], () => MoveSelectedInShow(-1));
        var down = TextButton(_texts["deck.customShows.moveDown"], () => MoveSelectedInShow(1));
        ToolTip.SetTip(up, _texts["deck.customShows.moveUp.tip"]);
        ToolTip.SetTip(down, _texts["deck.customShows.moveDown.tip"]);
        _slidePanel.AddHandler(KeyDownEvent, OnShowKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { add, remove, up, down } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        var showHost = new Panel { Children = { new ScrollViewer { Content = _slidePanel }, _dropLayer } };
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);
        var left = Column(_texts["deck.customShows.inDeck"], new ScrollViewer { Content = _deckPanel });
        var right = Column(_texts["deck.customShows.inShow"], showHost);
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(right, 2);
        columns.Children.Add(left);
        columns.Children.Add(middle);
        columns.Children.Add(right);
        columns.AddHandler(PointerPressedEvent, OnPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        columns.AddHandler(PointerMovedEvent, OnMoved, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        columns.AddHandler(PointerReleasedEvent, OnReleased, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        Grid.SetRow(columns, 2);
        editor.Children.Add(nameLabel);
        editor.Children.Add(_nameBox);
        editor.Children.Add(columns);
        return editor;
    }

    private Control Column(string title, Control body)
    {
        var frame = new Border
        {
            Child = body,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            MinHeight = 260,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BorderBrushProperty, Palette.Keys.Border).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(frame, 1);
        grid.Children.Add(SectionLabel(title));
        grid.Children.Add(frame);
        return grid;
    }

    private void SelectShow(int index)
    {
        _current = index >= 0 && index < _shows.Count ? _shows[index] : null;
        _editorHost.Children[0].IsVisible = _current is null;
        _editorHost.Children[1].IsVisible = _current is not null;
        foreach (var button in _showButtons) button.IsEnabled = _current is not null;

        if (_current is null) return;

        _nameBox.Text = _current.Name;
        _showSelected = -1;
        RebuildShowRows();
        if (_showList.SelectedIndex != index) _showList.SelectedIndex = index;
    }

    private void BuildDeckRows()
    {
        _deckPanel.Children.Clear();
        for (var i = 0; i < _deck.Slides.Count; i++)
        {
            var index = i;
            var row = Row(_deck.Slides[i]);
            row.Click += (_, _) =>
            {
                if (_dragging) return;
                _deckSelected = index;
                Mark(_deckPanel, index);
            };
            row.DoubleTapped += (_, _) => AddToShow(index, _current?.Ids.Count ?? 0);
            _deckPanel.Children.Add(row);
        }
        Mark(_deckPanel, _deckSelected);
    }

    private void RebuildShowRows()
    {
        var spare = _slidePanel.Children.OfType<SlideRow>()
            .GroupBy(row => row.SlideId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => new Queue<SlideRow>(group), StringComparer.Ordinal);
        _slidePanel.Children.Clear();
        if (_current is null) return;
        foreach (var id in _current.Ids)
        {
            if (!_slidesById.TryGetValue(id, out var slide)) continue;
            _slidePanel.Children.Add(spare.TryGetValue(id, out var reusable) && reusable.Count > 0 ? reusable.Dequeue() : ShowRow(slide));
        }
        Mark(_slidePanel, _showSelected);
    }

    private SlideRow ShowRow(Slide slide)
    {
        var row = Row(slide);
        row.Click += (_, _) =>
        {
            if (_dragging) return;
            _showSelected = _slidePanel.Children.IndexOf(row);
            Mark(_slidePanel, _showSelected);
        };
        row.DoubleTapped += (_, _) => RemoveFromShow(_slidePanel.Children.IndexOf(row));
        return row;
    }

    private void Mark(Panel panel, int selected)
    {
        for (var index = 0; index < panel.Children.Count; index++)
            if (panel.Children[index] is SlideRow row) row.Mark(index == selected);
    }

    private SlideRow Row(Slide slide)
    {
        var ratio = _deck.Size.Width.Value > 0 ? (double)_deck.Size.Height.Value / _deck.Size.Width.Value : 9.0 / 16.0;
        var picture = new Border { Background = Brushes.White, Child = _pictures.Create(_deck, slide, 64, 64 * ratio) };
        var label = new TextBlock { Text = LabelFor(slide), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(4, 2) }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        Grid.SetColumn(label, 1);
        line.Children.Add(picture);
        line.Children.Add(label);
        var highlight = new Border
        {
            BorderThickness = new Thickness(1),
            IsVisible = false,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BackgroundProperty, "PulseAccentSubtle").Themed(Border.BorderBrushProperty, "PulseAccent");
        var row = new SlideRow(slide.Id, line, highlight)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        Avalonia.Automation.AutomationProperties.SetName(row, label.Text);
        return row;
    }

    private int SlotAt(Point point)
    {
        var rows = _slidePanel.Children;
        for (var i = 0; i < rows.Count; i++)
            if (point.Y < rows[i].Bounds.Y + rows[i].Bounds.Height / 2) return i;
        return rows.Count;
    }

    private void OnPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        _dragging = false;
        _drag = null;
        var inShow = e.GetPosition(_slidePanel);
        var showIndex = _slidePanel.Children.ToList().FindIndex(row => row.Bounds.Contains(inShow));
        if (showIndex >= 0) { _drag = (false, showIndex); _dragOrigin = inShow; return; }
        var inDeck = e.GetPosition(_deckPanel);
        var deckIndex = _deckPanel.Children.ToList().FindIndex(row => row.Bounds.Contains(inDeck));
        if (deckIndex >= 0) { _drag = (true, deckIndex); _dragOrigin = e.GetPosition(_slidePanel); }
    }

    private void OnMoved(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_drag is null) return;
        var point = e.GetPosition(_slidePanel);
        if (!_dragging && Math.Abs(point.Y - _dragOrigin.Y) + Math.Abs(point.X - _dragOrigin.X) < 4) return;
        _dragging = true;
        var over = point.X >= 0 && point.X <= _slidePanel.Bounds.Width;
        _dropMarker.IsVisible = over;
        if (!over) return;
        var slot = SlotAt(point);
        var rows = _slidePanel.Children;
        _dropMarker.Width = _slidePanel.Bounds.Width;
        Canvas.SetTop(_dropMarker, slot < rows.Count ? rows[slot].Bounds.Y - 1 : rows.Count > 0 ? rows[^1].Bounds.Bottom : 0);
    }

    private void OnReleased(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        var drag = _drag;
        var dragging = _dragging;
        _drag = null;
        _dropMarker.IsVisible = false;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _dragging = false);
        if (drag is not { } source || !dragging) return;
        var point = e.GetPosition(_slidePanel);
        if (point.X < 0 || point.X > _slidePanel.Bounds.Width) return;
        var slot = SlotAt(point);
        if (source.FromDeck) AddToShow(source.Index, slot);
        else MoveInShow(source.Index, slot);
    }

    public void AddShow()
    {
        var name = UniqueName(_texts["deck.customShows.defaultName"]);
        var show = new WorkingShow { Name = name, Ids = [] };
        _shows.Add(show);
        RefreshList();
        SelectShow(_shows.Count - 1);
    }

    public void CopyShow()
    {
        if (_current is null) return;
        _shows.Add(new WorkingShow { Name = UniqueName(_current.Name), Ids = [.. _current.Ids] });
        RefreshList();
        SelectShow(_shows.Count - 1);
    }

    private void DeleteShow()
    {
        if (_current is null) return;
        var index = _shows.IndexOf(_current);
        _shows.Remove(_current);
        RefreshList();
        SelectShow(Math.Min(index, _shows.Count - 1));
    }

    private void PresentShow()
    {
        if (_current is null) return;
        var index = _shows.IndexOf(_current);
        var shows = Shows();
        if (index < 0 || shows[index].SlideIds.Count == 0) return;
        Completed?.Invoke(this, new CustomShowsResult(shows, shows[index]));
    }

    public IReadOnlyList<CustomShow> CurrentShows => Shows();

    private IReadOnlyList<CustomShow> Shows() =>
        _naming.Distinct([.. _shows.Select(s => s.ToShow())], _texts["deck.customShows.unnamed"]);

    private bool _refreshing;

    private void RefreshList()
    {
        var selected = _current is null ? _showList.SelectedIndex : _shows.IndexOf(_current);
        _refreshing = true;
        try
        {
            _showList.ItemsSource = _shows
                .Select(s => string.IsNullOrWhiteSpace(s.Name) ? _texts["deck.customShows.unnamed"] : s.Name)
                .ToList();
            if (selected >= 0 && selected < _shows.Count) _showList.SelectedIndex = selected;
        }
        finally
        {
            _refreshing = false;
        }
    }

    private WorkingShow FromShow(CustomShow show) =>
        new() { Name = show.Name, Ids = [.. show.SlideIds.Where(_slidesById.ContainsKey)] };

    private string LabelFor(Slide slide)
    {
        var number = _numbers.GetValueOrDefault(slide.Id);
        var title = slide.Placeholder(PlaceholderRole.Title)?.Text.PlainText;
        var label = string.IsNullOrWhiteSpace(title) ? $"{number}. {_texts["deck.slide"]}" : $"{number}. {title}";
        return slide.Hidden ? $"{label} ({_texts["deck.slide.accessibleHidden"]})" : label;
    }

    private string UniqueName(string baseName)
    {
        var name = baseName;
        var counter = 1;
        while (_shows.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            name = $"{baseName} {++counter}";
        return name;
    }

    private Button TextButton(string text, Action action)
    {
        var button = new Button
        {
            Content = text,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };

        button.Click += (_, _) => action();
        return button;
    }

    private TextBlock SectionLabel(string text) => new TextBlock
    {
        Text = HeadingCase.Capitals(text),
        FontWeight = FontWeight.SemiBold,
    }
        .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
        .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall))
        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
}
