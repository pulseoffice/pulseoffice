using PulseOffice.Foundation.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI;

public sealed class PivotZonesEditor
{
    private readonly SearchFolding _folding = new();

    private readonly PivotAggregation[] _aggregations =
    [
        PivotAggregation.Sum, PivotAggregation.Count, PivotAggregation.CountNumbers,
        PivotAggregation.Average, PivotAggregation.Max, PivotAggregation.Min,
        PivotAggregation.Median, PivotAggregation.DistinctCount,
    ];

    private readonly LedgerDialogKit _kit;
    private readonly IPivotPreviewer _previewer;
    private readonly Control _root;
    private readonly StackPanel _fieldList = new() { Spacing = 0 };
    private readonly Dictionary<PivotArea, (Border Frame, StackPanel Items)> _zones = [];
    private readonly PanelSearchBox _search;
    private (int Column, Point Start)? _press;

    public PivotZonesEditor(PivotLayoutModel model, LedgerDialogKit kit, IPivotPreviewer previewer, Control root)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _previewer = previewer ?? throw new ArgumentNullException(nameof(previewer));
        _root = root ?? throw new ArgumentNullException(nameof(root));

        var zoneGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall).Sized(Grid.RowSpacingProperty, m => m.SpacingSmall);
        foreach (var (area, index) in Model.Areas.Select((area, index) => (area, index)))
        {
            var zone = Zone(area);
            Grid.SetColumn(zone, index % 2);
            Grid.SetRow(zone, index / 2);
            zoneGrid.Children.Add(zone);
        }

        Zones = zoneGrid;
        var fields = new StackPanel { Children = { kit.Caption("pivot.fields") } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _search = new PanelSearchBox(kit.Icons, kit["pivot.panel.search"]);
        _search.TextChanged += (_, _) => Filter();
        fields.Children.Add(_search);

        AutomationProperties.SetName(_fieldList, kit["pivot.fields"]);
        fields.Children.Add(new PanelListFrame(new ScrollViewer { MaxHeight = 200, Content = _fieldList, Padding = new Thickness(6, 4) }));
        fields.Children.Add(kit.Note(kit["pivot.dragHint"]));
        Fields = fields;

        root.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        root.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Model.Changed += (_, _) => Rebuild();
        Populate();
    }

    public PivotLayoutModel Model { get; }

    public Control Fields { get; }

    public Control Zones { get; }

    public IReadOnlyList<CheckBox> FieldBoxes => [.. _fieldList.Children.OfType<CheckBox>()];

    public IReadOnlyList<CheckBox> VisibleFieldBoxes => [.. FieldBoxes.Where(box => box.IsVisible)];

    public string SearchText
    {
        get => _search.Text ?? string.Empty;
        set
        {
            _search.Text = value;
        }
    }

    public Border ZoneFrame(PivotArea area) => _zones[area].Frame;

    public void Drop(int column, Point point)
    {
        foreach (var (area, zone) in _zones)
        {
            if (zone.Frame.TranslatePoint(new Point(0, 0), _root) is not { } origin) continue;
            var bounds = new Rect(origin, zone.Frame.Bounds.Size);
            if (!bounds.Contains(point)) continue;
            var index = zone.Items.Children.Count(item => item.TranslatePoint(new Point(0, item.Bounds.Height / 2), _root) is { } centre && centre.Y < point.Y);
            Model.PlaceShown(column, area, index);
            return;
        }
    }

    private Control Zone(PivotArea area)
    {
        var items = new StackPanel { Spacing = 2, MinHeight = 52 };
        var frame = new Border
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6),
            MinHeight = 84,
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 4,
                        Children =
                        {
                            _kit.Icons.Find("pivot.area." + AreaKey(area)) is { } icon
                                ? new IconView(icon, m => m.IconSize - 2).Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary)
                                : new TextBlock(),
                            _kit.Caption("pivot.zone." + AreaKey(area)),
                        },
                    },
                    items,
                },
            },
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BorderBrushProperty, Palette.Keys.Border).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
        AutomationProperties.SetName(frame, _kit["pivot.zone." + AreaKey(area)]);
        _zones[area] = (frame, items);
        return frame;
    }

    private void Rebuild()
    {
        var focused = TopLevel.GetTopLevel(_root)?.FocusManager?.GetFocusedElement() as Control;
        var keptChip = focused is Button && _zones.Values.Any(zone => zone.Items.Children.Contains(focused)) ? focused.Tag : null;
        var outdated = Chips();
        Populate();
        if (keptChip is int column && Chips().Except(outdated).FirstOrDefault(child => Equals(child.Tag, column)) is { } chip)
            chip.Focus(NavigationMethod.Tab);
        foreach (var zone in _zones.Values)
            foreach (var old in outdated) zone.Items.Children.Remove(old);
    }

    private List<Control> Chips() => [.. _zones.Values.SelectMany(zone => zone.Items.Children)];

    private void Populate()
    {
        if (_fieldList.Children.Count != Model.Columns.Count) CreateFieldBoxes();
        _syncingBoxes = true;
        foreach (var box in FieldBoxes) box.IsChecked = box.Tag is int column && Model.AreaOf(column) != PivotArea.Unused;
        _syncingBoxes = false;

        foreach (var (area, zone) in _zones)
        {
            foreach (var column in Model.Shown(area)) zone.Items.Children.Add(Chip(column, area));
        }

        Filter();
    }

    private bool _syncingBoxes;

    private void CreateFieldBoxes()
    {
        _fieldList.Children.Clear();
        for (var column = 0; column < Model.Columns.Count; column++)
        {
            var index = column;
            var box = new CheckBox { Content = Model.Columns[column], Tag = index };
            box.IsCheckedChanged += (_, _) =>
            {
                if (!_syncingBoxes) Model.Toggle(index, box.IsChecked == true, _previewer.IsNumeric);
            };
            Draggable(box, index);
            _fieldList.Children.Add(box);
        }
    }

    private void Filter()
    {
        var wanted = _folding.Query(SearchText);
        foreach (var box in FieldBoxes)
            box.IsVisible = wanted.Finds(box.Content as string ?? string.Empty);
    }

    private Control Chip(int column, PivotArea area)
    {
        var values = column == PivotLayoutModel.ValuesEntry;
        var label = values ? "Σ " + _kit["pivot.valuesCaption"]
            : area == PivotArea.Value && !Model.IsCalculated(column)
            ? _kit.Texts.Format("pivot.valueChip", _kit["pivot.aggregation." + Camel(Model.AggregationOf(column).ToString())], Model.NameOf(column))
            : Model.NameOf(column);
        var menu = new ContextMenu();
        var items = new List<MenuItem>();
        foreach (var target in Model.Areas.Where(target => target != area && (values ? target is PivotArea.Row or PivotArea.Column : !Model.IsCalculated(column))))
        {
            var item = new MenuItem { Header = _kit.Texts.Format("pivot.moveTo", _kit["pivot.zone." + AreaKey(target)]) };
            item.Click += (_, _) => Model.PlaceShown(column, target);
            items.Add(item);
        }

        var remove = new MenuItem { Header = _kit["pivot.removeField"] };
        remove.Click += (_, _) => Model.Place(column, PivotArea.Unused);
        if (!values) items.Add(remove);
        if (!values && area == PivotArea.Value && !Model.IsCalculated(column))
            foreach (var aggregation in _aggregations)
            {
                var item = new MenuItem { Header = _kit["pivot.aggregation." + Camel(aggregation.ToString())] };
                item.Click += (_, _) => Model.Aggregate(column, aggregation);
                items.Add(item);
            }

        menu.ItemsSource = items;
        var chip = new Button
        {
            Content = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            ContextMenu = menu,
            Padding = new Thickness(6, 2),
            Tag = column,
        };
        chip.Classes.Add("dialogQuiet");
        ToolTip.SetTip(chip, label);
        AutomationProperties.SetName(chip, values ? _kit["pivot.valuesCaption"] : label);
        AutomationProperties.SetHelpText(chip, _kit["pivot.chipHelp"]);
        chip.Click += (_, _) => menu.Open(chip);
        chip.KeyDown += (_, args) =>
        {
            if (args.KeyModifiers != KeyModifiers.Alt) return;
            var areas = values ? [PivotArea.Column, PivotArea.Row] : Model.Areas.ToList();
            var position = Model.Shown(area).ToList().IndexOf(column);
            switch (args.Key)
            {
                case Key.Up: Model.PlaceShown(column, area, position - 1); break;
                case Key.Down: Model.PlaceShown(column, area, position + 1); break;
                case Key.Left: Model.PlaceShown(column, areas[(areas.IndexOf(area) + areas.Count - 1) % areas.Count]); break;
                case Key.Right: Model.PlaceShown(column, areas[(areas.IndexOf(area) + 1) % areas.Count]); break;
                default: return;
            }

            args.Handled = true;
        };
        Draggable(chip, column);
        return chip;
    }

    private void Draggable(Control control, int column) =>
        control.AddHandler(InputElement.PointerPressedEvent, (_, args) =>
        {
            if (args.GetCurrentPoint(_root).Properties.IsLeftButtonPressed) _press = (column, args.GetPosition(_root));
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_press is not { } press) return;
        var point = e.GetPosition(_root);
        foreach (var zone in _zones.Values)
            Highlight(zone.Frame, zone.Frame.TranslatePoint(new Point(0, 0), _root) is { } origin && new Rect(origin, zone.Frame.Bounds.Size).Contains(point) && Distance(press.Start, point) > 6);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_press is not { } press) return;
        _press = null;
        foreach (var zone in _zones.Values) Highlight(zone.Frame, false);
        var point = e.GetPosition(_root);
        if (Distance(press.Start, point) <= 6) return;
        Drop(press.Column, point);
        e.Handled = true;
    }

    private static void Highlight(Border frame, bool target)
    {
        if (frame.Classes.Contains("dropTarget") == target) return;
        frame.Classes.Set("dropTarget", target);
        frame.Themed(Border.BorderBrushProperty, target ? "PulseAccent" : Palette.Keys.Border);
        frame.BorderThickness = new Thickness(target ? 2 : 1);
    }

    private static double Distance(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static string AreaKey(PivotArea area) => Camel(area.ToString());

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
