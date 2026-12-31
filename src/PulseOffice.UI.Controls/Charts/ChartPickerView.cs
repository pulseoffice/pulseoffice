using PulseOffice.UI.Controls.Choices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Charts;

public sealed record ChartPickerServices(
    IChartFamilyCatalog Families,
    IChartRecommender Recommender,
    IChartSampleData Samples,
    ChartRenderer Renderer,
    IChartSettingsMapper Mapper,
    IIconCatalog Icons,
    ITextCatalog Texts,
    IChartTypeTiles Tiles,
    IChartTypeTitles? TypeTitles = null,
    IChartSeriesRequirements? Requirements = null);

public sealed class ChartPickerView : UserControl, IDialogContent, IDialogFooterOwner
{
    private const double FamilyListWidth = 210;
    private const double TileWidth = 150;
    private const double ThumbnailHeight = 72;
    private const int TilesPerRow = 5;
    private const double FamilyIconSize = 18;

    private readonly ChartPickerRequest _request;
    private readonly ChartPickerServices _services;
    private DialogChrome? _chrome;
    private readonly List<ChartPickerSection> _sections;
    private readonly List<Button> _sectionButtons = [];
    private readonly List<Button> _tiles = [];
    private readonly WrapPanel _tilePanel;
    private readonly TextBlock _sectionTitle = new();
    private readonly TextBlock _typeName = new();
    private readonly ChartPreview _preview;
    private readonly TextBox _title = new();
    private readonly ComboBox _legend = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _header = new();
    private readonly TextBox _categoryAxis = new();
    private readonly TextBox _valueAxis = new();
    private readonly CheckBox _grid = new();
    private readonly ComboBox _seriesLayout = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ChartEditorFields _fields;
    private readonly ChartAxisScaleEditor _axes;
    private readonly ChartSeriesFormatEditor _seriesFormats;
    private readonly ChartDataLabelEditor _dataLabels;
    private readonly ChartPieSplitEditor _pieSplit;
    private readonly List<Control> _pages = [];
    private readonly ContentControl _page = new();

    private static readonly LegendPosition[] LegendPositions =
    [
        LegendPosition.None, LegendPosition.Right, LegendPosition.Left, LegendPosition.Top, LegendPosition.Bottom,
    ];

    private ChartData _data;
    private int _section;
    private ChartType _type;
    private bool _titleTouched;
    private bool _titleFollowsType;

    private readonly IChartTypeTitles _typeTitles;

    private readonly IChartSeriesRequirements _requirements;

    private readonly TextBlock _requirement;

    private readonly Button _insert;

    public ChartPickerView(ChartPickerRequest request, ChartPickerServices services)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _preview = new ChartPreview(services.Renderer, request.Culture) { Accents = request.Palette };
        _tilePanel = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Left,
        }
            .Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall)
            .Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall)
            .Sized(WrapPanel.MaxWidthProperty, m => TilesPerRow * (TileWidth + m.SpacingSmall));
        _data = request.Data(request.Settings);
        _fields = new ChartEditorFields(services.Texts, request.Culture);
        _typeTitles = services.TypeTitles ?? new ChartTypeTitles(services.Texts);
        _requirements = services.Requirements ?? new ChartSeriesRequirements();
        _axes = new ChartAxisScaleEditor(_fields, request.Settings.CategoryAxisScale, request.Settings.ValueAxisScale, request.Settings.SecondaryValueAxisScale);
        _axes.Changed += (_, _) => Refresh();
        _seriesFormats = new ChartSeriesFormatEditor(_fields, request.Settings.SeriesFormats, SeriesNames(), request.Settings.SeriesColors, request.Settings.SeriesTypes);
        _seriesFormats.Changed += (_, _) => Refresh();
        _dataLabels = new ChartDataLabelEditor(_fields, request.Settings.ShowDataLabels, request.Settings.DataLabels);
        _dataLabels.Changed += (_, _) => Refresh();
        _pieSplit = new ChartPieSplitEditor(_fields, request.Settings.PieSplit);
        _pieSplit.Changed += (_, _) => Refresh();
        _sections = BuildSections(services.Recommender.Recommend(_data, request.Culture));
        _type = _sections[0].Types[0];
        _section = 0;

        Footer = new DialogFooter()
            .WithNote(string.Empty, out _requirement)
            .WithCancel(Texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(Texts["chart.picker.insert"], Confirm, out _insert, primary: true);

        Focusable = true;
        Content = Layout();

        ShowSection(_section, keepType: true);
        AttachedToVisualTree += (_, _) => Focus();
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    private ITextCatalog Texts => _services.Texts;

    private List<ChartPickerSection> BuildSections(IReadOnlyList<ChartType> recommended) =>
    [
        RecommendedSection(recommended),
        .. _services.Families.Families.Select(info =>
            new ChartPickerSection(info.Family, $"chart.family.{Lower(info.Family.ToString())}", info.Types)),
    ];

    private Control Layout()
    {
        var layout = new Grid().SizedColumns($"{FamilyListWidth},Auto,*");
        var divider = new Border { Width = 1 }.Sized(Border.MarginProperty, m => new Thickness(m.SpacingLarge, 0))
            .Themed(Border.BackgroundProperty, Palette.Keys.Border);
        var main = Main();
        Grid.SetColumn(divider, 1);
        Grid.SetColumn(main, 2);
        layout.Children.Add(FamilyList());
        layout.Children.Add(divider);
        layout.Children.Add(main);
        return layout;
    }

    private Control FamilyList()
    {
        var stack = new StackPanel { Spacing = 2 };

        for (var i = 0; i < _sections.Count; i++)
        {
            if (i == 1) stack.Children.Add(Caption(Texts["chart.picker.families"]));

            var index = i;
            var section = _sections[i];
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { Icon(section.TitleKey), new TextBlock { Text = Texts[section.TitleKey], VerticalAlignment = VerticalAlignment.Center } },
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

            var button = new ChoiceButton
            {
                Content = row,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                BorderThickness = default,
            }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 6)).Sized(Button.MinHeightProperty, m => m.TargetHeight);

            button.Classes.Add("ribbon");
            Avalonia.Automation.AutomationProperties.SetName(button, Texts[section.TitleKey]);
            button.Click += (_, _) => ShowSection(index, keepType: false);
            _sectionButtons.Add(button);
            stack.Children.Add(button);
        }

        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = stack,
        };
    }

    private Control Icon(string key)
    {
        if (_services.Icons.Find(key) is not { } geometry) return new Border().Sized(Border.WidthProperty, m => m.Scaled(FamilyIconSize));
        return new IconView(geometry, m => m.IconOf(FamilyIconSize)) { VerticalAlignment = VerticalAlignment.Center };
    }

    private Control Main()
    {
        _sectionTitle.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading);
        _sectionTitle.FontWeight = FontWeight.SemiBold;
        _typeName.FontWeight = FontWeight.SemiBold;
        _typeName.TextTrimming = TextTrimming.CharacterEllipsis;

        var tiles = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _tilePanel,
        }.Sized(ScrollViewer.MaxHeightProperty, m => (ThumbnailHeight + 44) * 2 + m.SpacingSmall);

        var previewFrame = new LandscapeBox { Child = new RoundedFrame(_preview, m => m.RadiusSoft) };

        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*"),
            }.SizedColumns("*,Auto,320");

        Place(grid, _sectionTitle, 0, 0, 3);
        Place(grid, tiles, 1, 0, 3);
        Place(grid, Caption(Texts["chart.picker.preview"]), 2, 0, 1);
        Place(grid, _typeName, 3, 0, 1);
        Place(grid, previewFrame, 4, 0, 1);
        var gap = new Border().Sized(Border.WidthProperty, m => m.SpacingLarge);
        Place(grid, gap, 4, 1, 1);
        Place(grid, Options(), 4, 2, 1);
        _typeName.Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));
        tiles.Sized(ScrollViewer.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, m.SpacingMedium));
        return grid;
    }

    private void Place(Grid grid, Control control, int row, int column, int span)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        Grid.SetColumnSpan(control, span);
        grid.Children.Add(control);
    }

    private Control Options()
    {
        var settings = _request.Settings;

        _title.Text = settings.Title ?? string.Empty;
        _titleFollowsType = _request.SuggestsTitle || _typeTitles.FollowsType(settings.Title, settings.Type);
        _title.TextChanged += (_, _) =>
        {
            if (_title.IsFocused) _titleTouched = true;
            Refresh();
        };

        _categoryAxis.Text = settings.CategoryAxisTitle ?? string.Empty;
        _categoryAxis.PlaceholderText = Texts["chart.axis.category"];
        _categoryAxis.TextChanged += (_, _) => Refresh();
        _valueAxis.Text = settings.ValueAxisTitle ?? string.Empty;
        _valueAxis.PlaceholderText = Texts["chart.axis.value"];
        _valueAxis.TextChanged += (_, _) => Refresh();

        _legend.ItemsSource = LegendPositions.Select(position => Texts[$"chart.legend.{Lower(position.ToString())}"]).ToArray();
        _legend.SelectedIndex = Math.Max(0, Array.IndexOf(LegendPositions, settings.Legend));
        _legend.SelectionChanged += (_, _) => Refresh();

        Check(_grid, "chart.showGridLines", settings.ShowGridLines, Refresh);
        Check(_header, "chart.firstRowIsHeader", settings.FirstRowIsHeader, Reload);
        _header.IsEnabled = _request.HeaderEditable;

        _seriesLayout.ItemsSource = new[] { Texts["chart.series.inColumns"], Texts["chart.series.inRows"] };
        _seriesLayout.SelectedIndex = settings.SeriesInColumns ? 0 : 1;
        _seriesLayout.IsEnabled = _request.SeriesOrientationEditable;
        _seriesLayout.SelectionChanged += (_, _) => Reload();

        Avalonia.Automation.AutomationProperties.SetName(_title, Texts["chart.title"]);
        Avalonia.Automation.AutomationProperties.SetName(_categoryAxis, Texts["chart.axis.category"]);
        Avalonia.Automation.AutomationProperties.SetName(_valueAxis, Texts["chart.axis.value"]);
        Avalonia.Automation.AutomationProperties.SetName(_legend, Texts["chart.legend"]);
        Avalonia.Automation.AutomationProperties.SetName(_seriesLayout, Texts["chart.picker.data"]);

        _pages.Add(Page(
            Caption(Texts["chart.title"]),
            _title,
            Caption(Texts["chart.axes"]),
            _categoryAxis,
            _valueAxis,
            Caption(Texts["chart.picker.appearance"]),
            FieldLabel(Texts["chart.legend"]),
            _legend,
            _grid));
        _pages.Add(Page(_axes));
        _pages.Add(Page(
            _seriesFormats,
            Caption(Texts["chart.pieSplit"]),
            _pieSplit));
        _pages.Add(Page(_dataLabels));
        _pages.Add(Page(DataOptions(settings)));

        var tabs = new PageTabStrip(
        [
            Texts["chart.tab.general"], Texts["chart.tab.axes"], Texts["chart.tab.series"], Texts["chart.tab.labels"], Texts["chart.tab.data"],
        ]) { ListName = Texts["a11y.sections"] };
        tabs.SelectionChanged += (_, index) => _page.Content = _pages[Math.Clamp(index, 0, _pages.Count - 1)];
        _page.Content = _pages[0];

        var panel = new DockPanel();
        DockPanel.SetDock(tabs, Dock.Top);
        tabs.Sized(PageTabStrip.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));
        panel.Children.Add(tabs);
        panel.Children.Add(_page);
        return panel;
    }

    private Control Page(params Control[] children)
    {
        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        foreach (var child in children) stack.Children.Add(child);
        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = stack,
        };
    }

    private Control DataOptions(ChartSettings settings)
    {
        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        if (_request.DataEditor is { } editor)
        {
            var grid = editor.Grid(_data, _request.Culture);
            grid.Changed += (_, _) =>
            {
                _data = grid.Data;
                _request.DataEdited?.Invoke(_data);
                Refresh();
            };
            stack.Children.Add(grid);
            return stack;
        }

        stack.Children.Add(_seriesLayout);
        stack.Children.Add(_header);

        return stack;
    }

    private IReadOnlyList<string> SeriesNames() => _data.Series.Select(series => series.Name).ToArray();

    private void Check(CheckBox box, string key, bool value, Action changed)
    {
        box.Content = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Words(Texts[key]);
        box.IsChecked = value;
        box.IsCheckedChanged += (_, _) => changed();
    }

    private ChartPickerSection RecommendedSection(IReadOnlyList<ChartType> recommended) =>
        new(null, "chart.family.recommended",
            recommended.Count > 0 ? recommended : _services.Families.Families.SelectMany(info => info.Types).Take(1).ToList());

    private void Reload()
    {
        _data = _request.Data(CurrentSettings());
        _seriesFormats.ShowSeries(SeriesNames());
        var recommended = RecommendedSection(_services.Recommender.Recommend(_data, _request.Culture));
        var changed = !recommended.Types.SequenceEqual(_sections[0].Types);
        _sections[0] = recommended;

        if (changed && _section == 0) ShowSection(0, keepType: true);
        else Refresh();
    }

    private ChartSettings CurrentSettings() => new()
    {
        Type = _type,
        Title = _title.Text,
        Legend = SelectedLegend,
        FirstRowIsHeader = _header.IsChecked == true,
        SeriesInColumns = _seriesLayout.SelectedIndex != 1,
        CategoryAxisTitle = _categoryAxis.Text,
        ValueAxisTitle = _valueAxis.Text,
        ShowDataLabels = _dataLabels.ShowsLabels,
        DataLabels = _dataLabels.Options,
        ShowGridLines = _grid.IsChecked == true,
        SourceRange = _request.Settings.SourceRange,
        SeriesSources = _request.Settings.SeriesSources,
        ValueAxisScale = _axes.Scale(ChartAxisRole.Value),
        CategoryAxisScale = _axes.Scale(ChartAxisRole.Category),
        SecondaryValueAxisScale = _axes.Scale(ChartAxisRole.SecondaryValue),
        SeriesFormats = _seriesFormats.Formats,
        SeriesColors = _seriesFormats.Colours,
        SeriesTypes = _seriesFormats.Types,
        SeriesCount = _data.Series.Count,
        PieSplit = _pieSplit.Split,
    };

    private DialogChrome Chrome => _chrome ??= new DialogChrome(_services.Icons);

    private TextBlock Caption(string text) =>
        Chrome.Caption(text, m => new Thickness(0, m.SpacingSmall, 0, 2));

    private TextBlock FieldLabel(string text) => new TextBlock
    {
        Text = text,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private void ShowSection(int index, bool keepType)
    {
        _section = Math.Clamp(index, 0, _sections.Count - 1);
        var section = _sections[_section];

        for (var i = 0; i < _sectionButtons.Count; i++) _sectionButtons[i].MarkChosen(i == _section);

        _sectionTitle.Text = Texts[section.TitleKey];
        _tiles.Clear();
        _tilePanel.Children.Clear();
        foreach (var type in section.Types) _tilePanel.Children.Add(Tile(type));

        if (!keepType || !section.Types.Contains(_type)) _type = section.Types[0];
        Choose(_type);
    }

    private Button Tile(ChartType type)
    {
        var button = _services.Tiles.Tile(type, _request.Culture, TileWidth, ThumbnailHeight, _request.Palette);
        button.Click += (_, _) => Choose(type);
        button.DoubleTapped += (_, _) =>
        {
            Choose(type);
            Confirm();
        };
        _tiles.Add(button);
        return button;
    }

    private void Choose(ChartType type)
    {
        _type = type;
        foreach (var tile in _tiles) tile.MarkChosen(tile.Tag is ChartType tagged && tagged == type);
        Refresh();
    }

    private void Refresh()
    {
        if (!_titleTouched && _titleFollowsType && !_title.IsFocused)
            _title.Text = TypeName(_type);

        _typeName.Text = TypeName(_type);
        var met = _requirements.Met(_type, _data);
        _requirement.Text = met || _requirements.For(_type).NoticeKey is not { } notice ? string.Empty : Texts[notice];
        _insert.IsEnabled = met;
        var axes = _services.Renderer.DrawsAxes(_type);
        _categoryAxis.IsEnabled = axes;
        _valueAxis.IsEnabled = axes;
        _grid.IsEnabled = axes;
        _axes.IsEnabled = _services.Renderer.ScalesValues(_type);
        _pieSplit.IsEnabled = _type is ChartType.PieOfPie or ChartType.BarOfPie;
        _seriesFormats.ShowFor(_type);
        _preview.Show(Definition(), _data);
    }

    private ChartDefinition Definition() => _services.Mapper.Apply(new ChartDefinition
    {
        Id = "preview",
        Type = _type,
        SourceSheet = string.Empty,
        SourceRange = string.Empty,
    }, CurrentSettings() with { SourceRange = null });

    private LegendPosition SelectedLegend =>
        _legend.SelectedIndex >= 0 && _legend.SelectedIndex < LegendPositions.Length
            ? LegendPositions[_legend.SelectedIndex]
            : LegendPosition.Right;

    private void Confirm()
    {
        if (!_requirements.Met(_type, _data)) return;
        Completed?.Invoke(this, CurrentSettings());
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Source is TextBox or ComboBox)
        {
            base.OnKeyDown(e);
            return;
        }

        var types = _sections[_section].Types;
        var position = Math.Max(0, types.ToList().IndexOf(_type));
        int? target = e.Key switch
        {
            Key.Left => position - 1,
            Key.Right => position + 1,
            Key.Up => position - TilesPerRow,
            Key.Down => position + TilesPerRow,
            _ => null,
        };

        if (target is { } next)
        {
            Choose(types[Math.Clamp(next, 0, types.Count - 1)]);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            Confirm();
            e.Handled = true;
            return;
        }

        if (e.Key is Key.PageDown or Key.PageUp)
        {
            ShowSection(_section + (e.Key == Key.PageDown ? 1 : -1), keepType: false);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    private string TypeName(ChartType type) => _typeTitles.Name(type);

    private string Lower(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    private sealed record ChartPickerSection(ChartFamily? Family, string TitleKey, IReadOnlyList<ChartType> Types);
}
