using PulseOffice.UI.Controls.Choices;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed class ChartFormatSections(
    IChartSettingsMapper mapper,
    IChartFamilyCatalog families,
    ITextCatalog texts,
    ChartRenderer? renderer = null,
    IChartPartFocus? focus = null,
    IChartTypeTiles? tiles = null,
    IChartTypeTitles? typeTitles = null,
    IChartLooks? looks = null) : IFormatSectionProvider
{
    private readonly IChartLooks _looks = looks ?? new ChartLooks();

    private static readonly LegendPosition[] LegendPositions =
    [
        LegendPosition.None, LegendPosition.Right, LegendPosition.Left, LegendPosition.Top, LegendPosition.Bottom,
    ];

    private readonly ChartRenderer _renderer = renderer ?? new ChartRenderer();

    private (string? Chart, int Series)? _shownSeries;

    private readonly IChartTypeTitles _typeTitles = typeTitles ?? new ChartTypeTitles(texts);

    private ChartSettings Retyped(ChartSettings settings, ChartType type) =>
        settings with { Type = type, Title = _typeTitles.Retitled(settings.Title, settings.Type, type) };

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target is not IChartFormatTarget { ChartSource: { } source } chartTarget || target.Content is not ChartDefinition) yield break;
        var binding = new ChartBinding(chartTarget, source, mapper);
        yield return new FormatSection(ChartPartFocus.TypeSection, () => TypeSection(binding));
        yield return new FormatSection("chartDesign", () => DesignSection(binding));
        yield return new FormatSection("chartTitles", () => TitlesSection(binding));
        yield return new FormatSection("chartLegend", () => LegendSection(binding));
        yield return new FormatSection("chartAxes", () => AxesSection(binding));
        yield return new FormatSection("chartSeries", () => SeriesSection(binding));
        yield return new FormatSection("chartLabels", () => LabelsSection(binding));
        yield return new FormatSection("chartData", () => new ChartDataFormatSection(binding, Fields(binding)));
        if (ChartStatisticalEditor.Applies(binding.Settings.Type))
            yield return new FormatSection("chartStatistics", () => StatisticsSection(binding));
    }

    private Control StatisticsSection(ChartBinding binding)
    {
        var settings = binding.Settings;
        var editor = new ChartStatisticalEditor(Fields(binding), settings.Type, settings.Statistical);
        editor.Changed += (_, _) => binding.Change("statistics", current => current with { Statistical = editor.Layout });
        return editor;
    }

    private ChartEditorFields Fields(ChartBinding binding) => new(texts, binding.Source.Culture);

    private StackPanel Stack() => new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

    private Control TypeSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var type = binding.Settings.Type;
        var infos = families.Families;
        var familyIndex = Math.Max(0, infos.ToList().FindIndex(info => info.Family == families.FamilyOf(type)));
        var ready = false;
        ComboBox? types = null;
        ComboBox? family = null;
        family = fields.Choice("chart.panel.family", infos.Select(info => $"chart.family.{fields.Lower(info.Family.ToString())}"), () =>
        {
            if (!ready || types is null) return;
            ready = false;
            Fill(types, infos[FamilyIndex()].Types, null);
            ready = true;
            Chosen();
        });
        family.SelectedIndex = familyIndex;
        if (tiles is not null) return TileSection(binding, fields, family, infos, familyIndex, type);
        types = fields.Choice("chart.panel.type", [], Chosen);
        Fill(types, infos[familyIndex].Types, type);
        ready = true;

        int FamilyIndex() => Math.Clamp(family?.SelectedIndex ?? 0, 0, infos.Count - 1);

        void Fill(ComboBox box, IReadOnlyList<ChartType> list, ChartType? selected)
        {
            box.ItemsSource = list.Select(item => texts[$"chart.type.{fields.Lower(item.ToString())}"]).ToArray();
            box.SelectedIndex = selected is { } chosen ? Math.Max(0, list.ToList().IndexOf(chosen)) : 0;
        }

        void Chosen()
        {
            if (!ready || types is null) return;
            var list = infos[FamilyIndex()].Types;
            var chosen = list[Math.Clamp(types.SelectedIndex, 0, list.Count - 1)];
            binding.Change("type", settings => Retyped(settings, chosen));
        }

        var stack = Stack();
        stack.Children.Add(fields.Field("chart.panel.family", family));
        stack.Children.Add(fields.Field("chart.panel.type", types));
        return stack;
    }

    private const double PanelTileWidth = 120;
    private const double PanelThumbnailHeight = 52;

    private Control TileSection(ChartBinding binding, ChartEditorFields fields, ComboBox family, IReadOnlyList<ChartFamilyInfo> infos, int familyIndex, ChartType current)
    {
        var gallery = new WrapPanel { Orientation = Avalonia.Layout.Orientation.Horizontal }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall / 2).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall / 2);
        Avalonia.Automation.AutomationProperties.SetName(gallery, texts["chart.panel.type"]);
        var chosen = current;
        void Fill(int index)
        {
            gallery.Children.Clear();
            foreach (var type in infos[index].Types)
            {
                var tile = tiles!.Tile(type, binding.Source.Culture, PanelTileWidth, PanelThumbnailHeight);
                tile.MarkChosen(type == chosen);
                tile.Click += (_, _) =>
                {
                    chosen = type;
                    foreach (var other in gallery.Children) other.MarkChosen(ReferenceEquals(other, tile));
                    binding.Change("type", settings => Retyped(settings, type));
                };
                gallery.Children.Add(tile);
            }
        }
        Fill(familyIndex);
        family.SelectionChanged += (_, _) => Fill(Math.Clamp(family.SelectedIndex, 0, infos.Count - 1));
        var stack = Stack();
        stack.Children.Add(fields.Field("chart.panel.family", family));
        stack.Children.Add(gallery);
        return stack;
    }

    private Control TitlesSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var settings = binding.Settings;
        var stack = Stack();
        stack.Children.Add(fields.Field("chart.title", Text(fields, "chart.title", settings.Title, value => binding.Change("title", current => current with { Title = value }))));
        var axes = _renderer.DrawsAxes(settings.Type);
        var category = Text(fields, "chart.axis.category", settings.CategoryAxisTitle, value => binding.Change("categoryTitle", current => current with { CategoryAxisTitle = value }));
        var value = Text(fields, "chart.axis.value", settings.ValueAxisTitle, text => binding.Change("valueTitle", current => current with { ValueAxisTitle = text }));
        category.IsEnabled = axes;
        value.IsEnabled = axes;
        stack.Children.Add(fields.Field("chart.axis.category", category));
        stack.Children.Add(fields.Field("chart.axis.value", value));
        return stack;
    }

    private static TextBox Text(ChartEditorFields fields, string key, string? value, Action<string?> change)
    {
        var box = new TextBox { Text = value ?? string.Empty };
        Avalonia.Automation.AutomationProperties.SetName(box, fields.Texts[key]);
        box.TextChanged += (_, _) => change(string.IsNullOrEmpty(box.Text) ? null : box.Text);
        return box;
    }

    private Control LegendSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var ready = false;
        ComboBox? legend = null;
        legend = fields.Choice("chart.legend", LegendPositions.Select(position => $"chart.legend.{fields.Lower(position.ToString())}"), () =>
        {
            if (!ready || legend is null) return;
            var position = LegendPositions[Math.Clamp(legend.SelectedIndex, 0, LegendPositions.Length - 1)];
            binding.Change("legend", settings => settings with { Legend = position });
        });
        legend.SelectedIndex = Math.Max(0, Array.IndexOf(LegendPositions, binding.Settings.Legend));
        ready = true;
        var stack = Stack();
        stack.Children.Add(fields.Field("chart.legend", legend));
        return stack;
    }

    private Control AxesSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var settings = binding.Settings;
        var grid = fields.Check("chart.showGridLines", () => { });
        grid.IsChecked = settings.ShowGridLines;
        grid.IsCheckedChanged += (_, _) => binding.Change("grid", current => current with { ShowGridLines = grid.IsChecked == true });
        grid.IsEnabled = _renderer.DrawsAxes(settings.Type);
        var axes = new ChartAxisScaleEditor(fields, settings.CategoryAxisScale, settings.ValueAxisScale, settings.SecondaryValueAxisScale)
        {
            IsEnabled = _renderer.ScalesValues(settings.Type),
        };
        if (focus?.Axis is { } pointed) axes.Show(pointed);
        axes.Changed += (_, _) => binding.Change($"axis.{axes.Shown}", current => current with
        {
            CategoryAxisScale = axes.Scale(ChartAxisRole.Category),
            ValueAxisScale = axes.Scale(ChartAxisRole.Value),
            SecondaryValueAxisScale = axes.Scale(ChartAxisRole.SecondaryValue),
        });
        var stack = Stack();
        stack.Children.Add(grid);
        stack.Children.Add(axes);
        return stack;
    }

    private Control SeriesSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var settings = binding.Settings;
        var series = new ChartSeriesFormatEditor(fields, settings.SeriesFormats, binding.SeriesNames(), settings.SeriesColors, settings.SeriesTypes);
        series.ShowFor(settings.Type);
        var chart = binding.Chart?.Id;
        if (focus?.Series is { } pointed) series.Choose(pointed);
        else if (_shownSeries is { } kept && kept.Chart == chart) series.Choose(kept.Series);
        _shownSeries = (chart, series.Shown);
        series.ShownChanged += (_, _) => _shownSeries = (chart, series.Shown);
        series.Changed += (_, _) =>
        {
            _shownSeries = (chart, series.Shown);
            binding.Change($"series.{series.Shown}", current => current with { SeriesFormats = series.Formats, SeriesColors = series.Colours, SeriesTypes = series.Types });
        };
        var split = new ChartPieSplitEditor(fields, settings.PieSplit) { IsEnabled = settings.Type is ChartType.PieOfPie or ChartType.BarOfPie };
        split.Changed += (_, _) => binding.Change("pieSplit", current => current with { PieSplit = split.Split });
        var stack = Stack();
        stack.Children.Add(series);
        stack.Children.Add(Caption("chart.pieSplit"));
        stack.Children.Add(split);
        return stack;
    }

    private Control DesignSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var count = binding.SeriesNames().Count;
        var ready = false;
        ComboBox? scheme = null;
        scheme = fields.Choice("chart.colourScheme", _looks.Schemes.Select(item => $"chart.colourScheme.{item.Key}"), () =>
        {
            if (!ready || scheme is not { SelectedIndex: >= 0 and var index } || index >= _looks.Schemes.Count) return;
            binding.Change("colourScheme", current => _looks.Coloured(current, _looks.Schemes[index], count));
        });
        scheme.SelectedIndex = -1;
        scheme.PlaceholderText = texts["chart.colourScheme.choose"];
        ComboBox? style = null;
        style = fields.Choice("chart.style", _looks.Styles.Select(item => $"chart.style.{item.Key}"), () =>
        {
            if (!ready || style is not { SelectedIndex: >= 0 and var index } || index >= _looks.Styles.Count) return;
            binding.Change("style", current => _looks.Styled(current, _looks.Styles[index], count));
        });
        style.SelectedIndex = -1;
        style.PlaceholderText = texts["chart.style.choose"];
        var chart = binding.Chart;
        var switcher = new Button
        {
            Content = texts["chart.switchRowColumn"],
            IsEnabled = chart is { HasSeriesSources: false, IsPivotChart: false },
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        };
        switcher.Click += (_, _) => binding.Change("switchRowColumn", _looks.Switched);
        ready = true;
        var stack = Stack();
        stack.Children.Add(fields.Field("chart.colourScheme", scheme));
        stack.Children.Add(fields.Field("chart.style", style));
        stack.Children.Add(switcher);
        return stack;
    }

    private Control LabelsSection(ChartBinding binding)
    {
        var fields = Fields(binding);
        var settings = binding.Settings;
        var labels = new ChartDataLabelEditor(fields, settings.ShowDataLabels, settings.DataLabels);
        labels.Changed += (_, _) => binding.Change("labels", current => current with { ShowDataLabels = labels.ShowsLabels, DataLabels = labels.Options });
        return labels;
    }

    private TextBlock Caption(string key) => new TextBlock
    {
        Text = texts[key],
        FontWeight = FontWeight.SemiBold,
    }
        .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
        .Sized(TextBlock.MarginProperty, m => new Avalonia.Thickness(0, m.SpacingSmall, 0, 0))
        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
}

public sealed class ChartBinding(IChartFormatTarget target, ChartEditSource source, IChartSettingsMapper mapper)
{
    public ChartEditSource Source => source;

    public ChartDefinition? Chart => target.Content as ChartDefinition;

    public ChartSettings Settings => Chart is { } chart ? Shown(chart) : new ChartSettings { Type = ChartType.Column };

    public ChartData Data(ChartSettings settings) =>
        Chart is { } chart && source.Settle(mapper.Apply(chart, settings)) is var applied ? applied.Coloured(source.Data(applied)) : ChartData.Empty;

    public IReadOnlyList<string> SeriesNames() => [.. Data(Settings).Series.Select(series => series.Name)];

    public void Change(string field, Func<ChartSettings, ChartSettings> edit)
    {
        if (Chart is not { } chart) return;
        var updated = source.Settle(mapper.Apply(chart, edit(Shown(chart))));
        target.ChangeContent($"chart.{field}", content => content is ChartDefinition ? updated : content);
    }

    private ChartSettings Shown(ChartDefinition chart) =>
        mapper.From(chart) is { SourceRange: not null } settings ? settings with { SourceRange = source.ShownRange(chart) ?? settings.SourceRange } : mapper.From(chart);
}
