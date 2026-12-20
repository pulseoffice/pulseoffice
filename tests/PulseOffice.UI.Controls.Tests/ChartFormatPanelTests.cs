using Avalonia;
using Avalonia.LogicalTree;
using PulseOffice.Charts;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ChartFormatPanelTests
{
    private static readonly ChartDefinition Chart = new()
    {
        Id = "c", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty, ChartTitle = "Sales", Legend = LegendPosition.Right,
    };

    private sealed class Target(ChartDefinition chart, bool chartSource = true, ChartEditSource? source = null) : IChartFormatTarget
    {
        private readonly UndoStack _history = new();
        private readonly FormatEditRounds _rounds = new();

        public ChartDefinition Current { get; private set; } = chart;

        public UndoStack History => _history;

        public FormatEditRounds Rounds => _rounds;

        public string Identity => "chart";

        public object State => Current;

        public EmbeddedObject? Content => Current;

        public ChartEditSource? ChartSource => chartSource
            ? source ?? new ChartEditSource { Data = _ => ChartData.Empty, Culture = System.Globalization.CultureInfo.InvariantCulture, DataLayoutEditable = false }
            : null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
        {
            var before = Current;
            var after = (ChartDefinition)change(Current);
            using (_history.BeginTransaction("chart", _rounds.Key(Identity, field)))
            {
                Current = after;
                _history.Push(new DelegateAction("chart", () => Current = after, () => Current = before));
            }
        }
    }

    private static ChartFormatSections Sections() => new(new ChartSettingsMapper(), new ChartFamilyCatalog(), new TextCatalog(UiLanguage.English));

    [Fact]
    public void A_chart_target_gets_every_chart_section_in_order()
    {
        var keys = Sections().Sections(new Target(Chart)).Select(section => section.Key).ToArray();

        Assert.Equal(["chartType", "chartTitles", "chartLegend", "chartAxes", "chartSeries", "chartLabels", "chartData"], keys);
    }

    [Fact]
    public Task The_type_section_is_a_thumbnail_gallery_whose_tile_changes_the_type() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var tiles = new ChartTypeTiles(new ChartRenderer(texts), new ChartSampleData(texts), new ChartFamilyCatalog(), texts);
        var sections = new ChartFormatSections(new ChartSettingsMapper(), new ChartFamilyCatalog(), texts, tiles: tiles);
        var target = new Target(Chart);

        var section = sections.Sections(target).First(candidate => candidate.Key == ChartPartFocus.TypeSection).Build();
        var buttons = section.GetLogicalDescendants().OfType<Avalonia.Controls.Button>().ToList();
        var checkedType = Assert.Single(buttons, button => button.Classes.Contains("checked")).Tag;
        var other = buttons.First(button => !button.Classes.Contains("checked"));
        other.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));

        Assert.Equal(ChartType.Column, checkedType);
        Assert.Equal(other.Tag, target.Current.Type);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public void A_target_without_a_chart_source_gets_no_chart_section()
    {
        Assert.Empty(Sections().Sections(new Target(Chart, chartSource: false)));
    }

    [Fact]
    public void Typing_a_title_is_one_undo_step_and_undo_restores_the_chart()
    {
        var target = new Target(Chart);
        var binding = new ChartBinding(target, target.ChartSource!, new ChartSettingsMapper());

        binding.Change("title", settings => settings with { Title = "S" });
        binding.Change("title", settings => settings with { Title = "Sa" });
        binding.Change("title", settings => settings with { Title = "Sales 2026" });

        Assert.Equal("Sales 2026", target.Current.ChartTitle);
        Assert.Single(target.History.DoneDescriptions);
        target.History.Undo();
        Assert.Equal("Sales", target.Current.ChartTitle);
    }

    [Fact]
    public void Changing_another_field_starts_a_new_step()
    {
        var target = new Target(Chart);
        var binding = new ChartBinding(target, target.ChartSource!, new ChartSettingsMapper());

        binding.Change("title", settings => settings with { Title = "T" });
        binding.Change("legend", settings => settings with { Legend = LegendPosition.Bottom });

        Assert.Equal(LegendPosition.Bottom, target.Current.Legend);
        Assert.Equal(2, target.History.DoneDescriptions.Count);
    }

    [Theory]
    [InlineData(200, 15, ChartPart.Title)]
    [InlineData(560, 200, ChartPart.Legend)]
    [InlineData(300, 200, ChartPart.Plot)]
    [InlineData(300, 385, ChartPart.CategoryAxis)]
    [InlineData(30, 200, ChartPart.ValueAxis)]
    public void A_point_on_the_chart_names_its_part(double x, double y, ChartPart expected)
    {
        Assert.Equal(expected, new ChartRenderer().PartAt(Chart, new Rect(0, 0, 600, 400), new Point(x, y)));
    }

    [Fact]
    public void Each_part_opens_its_panel_section()
    {
        var requests = new FormatPanelRequests();
        var focus = new ChartPartFocus(requests);

        focus.Point(Chart, new Rect(0, 0, 600, 400), new Point(560, 200));

        Assert.Equal("chartLegend", requests.Requested);
        Assert.Equal("chartLegend", focus.Take());
        Assert.Null(focus.Take());
    }

    [Fact]
    public void A_point_on_an_axis_names_the_axis_until_a_section_opens_without_a_point()
    {
        var focus = new ChartPartFocus(new FormatPanelRequests());

        focus.Point(Chart, new Rect(0, 0, 600, 400), new Point(30, 200));

        Assert.Equal(ChartAxisRole.Value, focus.Axis);
        Assert.Equal("chartAxes", focus.Take());
        Assert.Equal(ChartAxisRole.Value, focus.Axis);
        Assert.Null(focus.Take());
        Assert.Null(focus.Axis);
    }

    private static readonly ChartEditSource Ranged = new()
    {
        Data = _ => new ChartData(["North", "South"], [new ChartSeries("Units", [4, 7])]),
        Culture = System.Globalization.CultureInfo.InvariantCulture,
        RangeValidator = text => text.Contains(':', StringComparison.Ordinal),
        SeriesRanges = new ChartSeriesRangeEditing(_ => [new ChartSeriesSource(null, "Data.B2:B3", null)], text => text.Trim(), null),
    };

    private static (Target Target, ChartDataFormatSection Section) DataSection(ChartDefinition chart)
    {
        var target = new Target(chart, source: Ranged);
        var texts = new TextCatalog(UiLanguage.English);
        var metrics = PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact);
        var section = new ChartDataFormatSection(new ChartBinding(target, Ranged, new ChartSettingsMapper()),
            new ChartEditorFields(texts, metrics, System.Globalization.CultureInfo.InvariantCulture), metrics);
        return (target, section);
    }

    [Fact]
    public Task Editing_the_data_section_keeps_the_series_ranges() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        IReadOnlyList<ChartSeriesSource> stored = [new(null, "Other.C5:C9", "Other.A5:A9")];
        var (target, section) = DataSection(new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = "Data", SourceRange = "A1:B3", SeriesSources = stored });

        var window = new Avalonia.Controls.Window { Width = 400, Height = 700, Content = section };
        window.Show();
        var header = section.GetLogicalDescendants().OfType<Avalonia.Controls.CheckBox>().First();
        header.IsChecked = header.IsChecked != true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();

        Assert.Equal(stored, target.Current.SeriesSources);
        Assert.Single(target.History.DoneDescriptions);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_new_source_range_replaces_the_series_ranges() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (target, section) = DataSection(new ChartDefinition
        {
            Id = "c", Type = ChartType.Column, SourceSheet = "Data", SourceRange = "A1:B3", SeriesSources = [new(null, "Other.C5:C9", null)],
        });

        var window = new Avalonia.Controls.Window { Width = 400, Height = 700, Content = section };
        window.Show();
        section.GetLogicalDescendants().OfType<Avalonia.Controls.TextBox>().First(box => box.Text == "A1:B3").Text = "A1:B9";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();

        Assert.Equal("A1:B9", target.Current.SourceRange);
        Assert.Null(target.Current.SeriesSources);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_statistics_section_edits_the_histogram_binning() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var histogram = Chart with { Type = ChartType.Histogram };
        var target = new Target(histogram);
        var keys = Sections().Sections(target).Select(section => section.Key).ToArray();
        Assert.Equal("chartStatistics", keys[^1]);
        Assert.DoesNotContain("chartStatistics", Sections().Sections(new Target(Chart)).Select(section => section.Key));

        var editor = (Avalonia.Controls.Control)Sections().Sections(target).Last().Build();
        var window = new Avalonia.Controls.Window { Width = 400, Height = 500, Content = editor };
        window.Show();
        editor.GetLogicalDescendants().OfType<Avalonia.Controls.TextBox>().First().Text = "7";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();

        Assert.Equal(7, target.Current.Statistical.BinCount);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
