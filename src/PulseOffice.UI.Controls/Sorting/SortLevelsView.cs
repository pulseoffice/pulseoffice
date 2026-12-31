using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Sorting;

public sealed class SortLevelsView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint, IDialogInitialFocus
{
    private readonly SortLevelsRequest _request;
    private readonly ITextCatalog _texts;
    private readonly IIconCatalog _icons;
    private readonly StackPanel _rows = new() { Spacing = 2 };
    private readonly List<LevelRow> _shown = [];
    private readonly CheckBox _header;
    private readonly CheckBox _case;
    private readonly CheckBox _natural;
    private readonly CheckBox _direction;
    private Button? _confirm;
    private readonly TextBlock _warning;
    private readonly TextBox _newOrder;
    private readonly Button _addOrder;
    private IReadOnlyList<string> _orders;
    private bool _headerShown;
    private string? _refusal;

    public SortLevelsView(SortLevelsRequest request, ITextCatalog texts, IIconCatalog icons)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _direction = new CheckBox { Content = texts["sort.levels.leftToRight"], IsChecked = request.OffersDirection && request.LeftToRight, IsVisible = request.OffersDirection };
        Model = new SortLevelsModel(Math.Max(1, (LeftToRight ? request.RowHeaders : request.Headers).Count), request.Initial);

        _header = new CheckBox { Content = texts["sort.levels.hasHeader"], IsChecked = request.HasHeader, IsVisible = request.OffersHeaderChoice };
        _case = new CheckBox { Content = texts["sort.levels.caseSensitive"], IsChecked = request.CaseSensitive, IsVisible = request.OffersCase };
        _natural = new CheckBox { Content = texts["sort.levels.natural"], IsChecked = request.Natural, IsVisible = request.OffersNatural };
        _warning = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.Warning);

        _orders = request.CustomOrders;
        _headerShown = request.HasHeader;
        _newOrder = new TextBox { VerticalAlignment = VerticalAlignment.Center }.Sized(TextBox.MinWidthProperty, m => 18 * m.FontSize);
        AutomationProperties.SetName(_newOrder, texts["setting.ledger.sort.customLists.title"]);
        AutomationProperties.SetHelpText(_newOrder, texts["setting.ledger.sort.customLists.description"]);
        ToolTip.SetTip(_newOrder, texts["setting.ledger.sort.customLists.description"]);
        _addOrder = new Button { Content = texts["list.add"], IsEnabled = false, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_addOrder, $"{texts["list.add"]} – {texts["setting.ledger.sort.customLists.title"]}");

        Actions = new PanelActionBar(icons,
        [
            new PanelAction("add", "sort.level.add", texts["sort.levels.add"]),
            new PanelAction("copy", "sort.level.copy", texts["sort.levels.copy"]),
            new PanelAction("delete", "sort.level.delete", texts["sort.levels.delete"]),
            new PanelAction("up", "sort.level.up", texts["sort.levels.up"]) { StartsGroup = true },
            new PanelAction("down", "sort.level.down", texts["sort.levels.down"]),
        ]);
        Actions.Invoked += (_, key) => Run(key);

        var list = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _rows,
            Padding = new Thickness(2),
        }.Sized(ScrollViewer.MaxHeightProperty, m => 6 * (m.ControlHeight + 2 * m.SpacingSmall + 2));
        AutomationProperties.SetName(list, texts["sort.levels.list"]);

        var layout = new TwoPaneDialogLayout()
        {
            Header = new HelpTip(texts[request.ExplanationKey ?? "sort.levels.explanation"], texts),
        };
        var levels = layout.AddSection(texts["sort.levels.section"]);
        levels.Add(null, new StackPanel { Children = { new PanelListFrame(list), Actions, _warning } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall), DialogRowKind.Wide);
        var options = layout.AddSection(texts["form.section.options"]);
        options.Add(null, _header, DialogRowKind.Indented);
        options.Add(null, _case, DialogRowKind.Indented);
        options.Add(null, _natural, DialogRowKind.Indented);
        options.Add(null, _direction, DialogRowKind.Indented);
        if (request.AddOrder is not null)
        {
            var line = new FillingWrapPanel { Filling = _newOrder }.Sized(FillingWrapPanel.SpacingProperty, m => m.SpacingMedium).Sized(FillingWrapPanel.LineSpacingProperty, m => m.SpacingSmall);
            line.Children.Add(_newOrder);
            line.Children.Add(_addOrder);
            options.Add(texts["setting.ledger.sort.customLists.title"], line);
        }
        options.IsVisible = request.AddOrder is not null || request.OffersHeaderChoice || request.OffersCase || request.OffersNatural || request.OffersDirection;
        Layout = layout;
        Content = layout;

        _header.IsCheckedChanged += (_, _) => KeepMarks();
        _addOrder.Click += (_, _) => AddOrder();
        _newOrder.TextChanged += (_, _) =>
        {
            _refusal = null;
            _addOrder.IsEnabled = !string.IsNullOrWhiteSpace(_newOrder.Text);
            Refresh();
        };
        _newOrder.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(_newOrder.Text)) return;
            AddOrder();
            e.Handled = true;
        };
        _direction.IsCheckedChanged += (_, _) => Model.Reset(Math.Max(1, ColumnNames.Count));
        Model.Changed += (_, _) => Rebuild();
        Model.SelectionChanged += (_, _) => Highlight();
        Model.Edited += (_, _) => Refresh();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

        Footer = new DialogFooter()
            .WithCancel(texts["dialog.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["sort.levels.confirm"], Confirm, out var confirm, primary: true);
        _confirm = confirm;

        Rebuild();
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public double? PreferredWidth => Math.Max(Layout.SuggestedWidth, (_orders.Count > 0 ? 63 : 52) * InterfaceMetrics.GetCurrent(this).FontSize);

    public InputElement? InitialFocus => _shown.Count > 0 ? _shown[0].Column : null;

    public TwoPaneDialogLayout Layout { get; }

    public SortLevelsModel Model { get; }

    public PanelActionBar Actions { get; }

    public CheckBox HeaderBox => _header;

    public CheckBox CaseBox => _case;

    public CheckBox NaturalBox => _natural;

    public CheckBox DirectionBox => _direction;

    public IReadOnlyList<ComboBox> ColumnBoxes => [.. _shown.Select(row => row.Column)];

    public IReadOnlyList<IconChoiceGroup> OrderGroups => [.. _shown.Select(row => row.Order)];

    public IReadOnlyList<ComboBox?> CustomBoxes => [.. _shown.Select(row => row.Custom)];

    public TextBox NewOrderBox => _newOrder;

    public Button AddOrderButton => _addOrder;

    public string Warning => _warning.IsVisible ? _warning.Text ?? string.Empty : string.Empty;

    public SortLevelsChoice Choice => new(Model.Levels, _header.IsChecked == true, _case.IsChecked == true) { LeftToRight = LeftToRight, Natural = _natural.IsChecked == true };

    private bool LeftToRight => _direction.IsChecked == true;

    private IReadOnlyList<string> ColumnNames =>
        _header.IsChecked == true || !_request.OffersHeaderChoice
            ? LeftToRight ? _request.RowHeaders : _request.Headers
            : LeftToRight ? _request.RowLetters : _request.Letters;

    private IReadOnlyList<SortMarkChoice> MarksOf(SortLevel level, bool header) =>
        _request.Marks?.Invoke(new SortMarkQuery(level.Column, level.SortOn, LeftToRight, header)) ?? [];

    private void KeepMarks()
    {
        var header = _header.IsChecked == true;
        for (var index = 0; index < Model.Levels.Count; index++)
        {
            var level = Model.Levels[index];
            if (level.SortOn == 0 || MarksOf(level, _headerShown).ElementAtOrDefault(level.Mark) is not { } chosen) continue;
            Model.Set(index, level with { Mark = Math.Max(0, MarksOf(level, header).ToList().IndexOf(chosen)) });
        }
        _headerShown = header;
        Rebuild();
    }

    private void AddOrder()
    {
        if (_request.AddOrder is not { } add || string.IsNullOrWhiteSpace(_newOrder.Text)) return;
        if (add(_newOrder.Text) is not { } added)
        {
            _refusal = _texts["setting.ledger.sort.customLists.description"];
            Refresh();
            return;
        }
        _orders = added.Orders;
        var level = Model.Levels[Model.Selected];
        if (level.SortOn == 0) Model.Set(Model.Selected, level with { CustomOrder = added.Added });
        _newOrder.Text = string.Empty;
        Rebuild();
        _shown[Model.Selected].Custom?.Focus();
    }

    private void Confirm()
    {
        if (Model.HasDuplicates) return;
        Completed?.Invoke(this, Choice);
    }

    private void Run(string key)
    {
        switch (key)
        {
            case "add": Model.Add(); break;
            case "copy": Model.CopySelected(); break;
            case "delete": Model.RemoveSelected(); break;
            case "up": Model.MoveUp(); break;
            case "down": Model.MoveDown(); break;
        }

        if (_shown.Count > Model.Selected) _shown[Model.Selected].Column.Focus();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Alt) return;
        var key = e.Key switch
        {
            Key.Up => "up",
            Key.Down => "down",
            Key.Insert or Key.OemPlus or Key.Add => "add",
            Key.Delete or Key.OemMinus or Key.Subtract => "delete",
            _ => null,
        };
        if (key is null) return;
        Actions.Press(key);
        e.Handled = true;
    }

    private void Rebuild()
    {
        _rows.Children.Clear();
        _shown.Clear();
        var names = ColumnNames;
        for (var index = 0; index < Model.Levels.Count; index++)
        {
            var row = new LevelRow(this, index, names);
            _shown.Add(row);
            _rows.Children.Add(row.Frame);
        }

        Refresh();
        Highlight();
    }

    private void Refresh()
    {
        Actions.SetEnabled("add", Model.CanAdd);
        Actions.SetEnabled("copy", Model.CanAdd);
        Actions.SetEnabled("delete", Model.CanRemove);
        Actions.SetEnabled("up", Model.CanMoveUp);
        Actions.SetEnabled("down", Model.CanMoveDown);
        _warning.Text = Model.HasDuplicates ? _texts["sort.levels.duplicate"] : _refusal;
        _warning.IsVisible = Model.HasDuplicates || _refusal is not null;
        if (_confirm is not null) _confirm.IsEnabled = !Model.HasDuplicates;
    }

    private void Highlight()
    {
        for (var index = 0; index < _shown.Count; index++)
        {
            var frame = _shown[index].Frame;
            frame.Classes.Set("selected", index == Model.Selected);
            if (index == Model.Selected) frame.Themed(Border.BackgroundProperty, "PulseAccentSubtle");
            else frame.Background = Brushes.Transparent;
        }

        Refresh();
    }

    private sealed class LevelRow
    {
        public LevelRow(SortLevelsView view, int index, IReadOnlyList<string> names)
        {
            var texts = view._texts;
            var level = view.Model.Levels[index];

            var label = new TextBlock
            {
                Text = texts[index == 0 ? "sort.levels.first" : "sort.levels.then"],
                VerticalAlignment = VerticalAlignment.Center,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
                .Sized(TextBlock.MinWidthProperty, m => 6 * m.FontSize)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

            Column = new ComboBox
            {
                ItemsSource = names,
                SelectedIndex = Math.Clamp(level.Column, 0, Math.Max(0, names.Count - 1)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(ComboBox.MinWidthProperty, m => 13 * m.FontSize);
            AutomationProperties.SetName(Column, $"{label.Text} – {texts["sort.levels.column"]}");

            var marked = view._request.SortOnChoices.Count > 0 && level.SortOn > 0;
            Order = new IconChoiceGroup(
                [
                    new IconChoice("ascending", "sort.ascending", texts[marked ? "sort.levels.onTop" : "sort.levels.ascending"]),
                    new IconChoice("descending", "sort.descending", texts[marked ? "sort.levels.onBottom" : "sort.levels.descending"]),
                ],
                view._icons, texts["sort.levels.order"], level.Descending ? 1 : 0, showLabels: true);

            var line = new FillingWrapPanel { Filling = Column }.Sized(FillingWrapPanel.SpacingProperty, m => m.SpacingMedium).Sized(FillingWrapPanel.LineSpacingProperty, m => m.SpacingSmall);
            line.Children.Add(label);
            line.Children.Add(Column);

            if (view._request.SortOnChoices.Count > 0)
            {
                SortOn = new ComboBox
                {
                    ItemsSource = view._request.SortOnChoices,
                    SelectedIndex = Math.Clamp(level.SortOn, 0, view._request.SortOnChoices.Count - 1),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                AutomationProperties.SetName(SortOn, texts["sort.levels.sortOn"]);
                ToolTip.SetTip(SortOn, texts["sort.levels.sortOn"]);
                line.Children.Add(SortOn);
                SortOn.SelectionChanged += (_, _) =>
                {
                    Store(view, index);
                    view.Rebuild();
                };

                if (marked)
                {
                    var marks = view.MarksOf(level, view._header.IsChecked == true);
                    Mark = new ComboBox
                    {
                        ItemsSource = marks.Count > 0 ? marks.Select(MarkItem).ToList() : [new TextBlock { Text = texts["sort.levels.noMarks"] }],
                        SelectedIndex = Math.Clamp(level.Mark, 0, Math.Max(marks.Count - 1, 0)),
                        IsEnabled = marks.Count > 0,
                        VerticalAlignment = VerticalAlignment.Center,
                    }.Sized(ComboBox.MinWidthProperty, m => 8 * m.FontSize);
                    AutomationProperties.SetName(Mark, texts["sort.levels.mark"]);
                    line.Children.Add(Mark);
                    Mark.SelectionChanged += (_, _) => Store(view, index);
                }
            }

            line.Children.Add(Order);

            if (view._orders.Count > 0)
            {
                Custom = new ComboBox
                {
                    ItemsSource = (IReadOnlyList<string>)[texts["sort.levels.noCustomOrder"], .. view._orders],
                    SelectedIndex = level.CustomOrder + 1,
                    VerticalAlignment = VerticalAlignment.Center,
                }.Sized(ComboBox.MaxWidthProperty, m => 15 * m.FontSize);
                AutomationProperties.SetName(Custom, texts["sort.levels.customOrder"]);
                ToolTip.SetTip(Custom, texts["sort.levels.customOrder"]);
                line.Children.Add(Custom);
                Custom.SelectionChanged += (_, _) => Store(view, index);
            }

            if (view._request.KeyTypes.Count > 0)
            {
                KeyType = new ComboBox
                {
                    ItemsSource = view._request.KeyTypes,
                    SelectedIndex = Math.Clamp(level.KeyType, 0, view._request.KeyTypes.Count - 1),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                AutomationProperties.SetName(KeyType, texts["sort.levels.keyType"]);
                ToolTip.SetTip(KeyType, texts["sort.levels.keyType"]);
                line.Children.Add(KeyType);
                KeyType.SelectionChanged += (_, _) => Store(view, index);
            }

            Frame = new Border
            {
                Child = line,
                Background = Brushes.Transparent,
            }
                .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall))
                .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

            Frame.AddHandler(InputElement.PointerPressedEvent, (_, _) => view.Model.Select(index), RoutingStrategies.Tunnel);
            Frame.AddHandler(InputElement.GotFocusEvent, (_, _) => view.Model.Select(index), RoutingStrategies.Bubble);
            Column.SelectionChanged += (_, _) =>
            {
                Store(view, index);
                if (Mark is not null) view.Rebuild();
            };
            Order.SelectionChanged += (_, _) => Store(view, index);
        }

        private static Control MarkItem(SortMarkChoice choice)
        {
            var text = new TextBlock { Text = choice.Label, VerticalAlignment = VerticalAlignment.Center };
            if (choice.ColorHex is not { } hex || !Color.TryParse(hex, out var color)) return text;
            var swatch = new Border { Background = new SolidColorBrush(color), BorderThickness = new Thickness(1) }
                .Sized(Border.WidthProperty, m => m.FontSize)
                .Sized(Border.HeightProperty, m => m.FontSize)
                .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, text } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        }

        public ComboBox? SortOn { get; }

        public ComboBox? Mark { get; }

        public Border Frame { get; }

        public ComboBox Column { get; }

        public IconChoiceGroup Order { get; }

        public ComboBox? Custom { get; }

        public ComboBox? KeyType { get; }

        private void Store(SortLevelsView view, int index)
        {
            var sortOn = SortOn is null ? 0 : Math.Max(SortOn.SelectedIndex, 0);
            var previous = view.Model.Levels[index];
            var sameMarks = sortOn == previous.SortOn && Math.Max(Column.SelectedIndex, 0) == previous.Column;
            view.Model.Set(index, new SortLevel(
                Math.Max(Column.SelectedIndex, 0),
                Order.SelectedIndex == 1,
                Custom is null ? -1 : Math.Max(Custom.SelectedIndex, 0) - 1,
                KeyType is null ? 0 : Math.Max(KeyType.SelectedIndex, 0))
            {
                SortOn = sortOn,
                Mark = sameMarks && Mark is not null ? Math.Max(Mark.SelectedIndex, 0) : 0,
            });
        }
    }
}

public interface ISortLevelsDialog
{
    Task<SortLevelsChoice?> AskAsync(SortLevelsRequest request, CancellationToken ct);
}

public sealed class SortLevelsDialog(IDialogService dialogs, ITextCatalog texts, IIconCatalog icons) : ISortLevelsDialog
{
    public Task<SortLevelsChoice?> AskAsync(SortLevelsRequest request, CancellationToken ct) =>
        dialogs.ShowAsync<SortLevelsChoice>(
            new SortLevelsView(request, texts, icons),
            new DialogOptions { TitleKey = request.TitleKey }, ct);
}
