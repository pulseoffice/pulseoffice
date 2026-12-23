using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Charts;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round382ChartPanelTests
{
    private static readonly ChartData TwoSeries = new(["a", "b"], [new ChartSeries("Sales", [1, 2]), new ChartSeries("Costs", [3, 4])]);

    private sealed class Target(ChartDefinition chart) : IChartFormatTarget
    {
        public ChartDefinition Current { get; private set; } = chart;

        public UndoStack History { get; } = new();

        public FormatEditRounds Rounds { get; } = new();

        public string Identity => "chart";

        public object State => Current;

        public EmbeddedObject? Content => Current;

        public ChartEditSource? ChartSource => new() { Data = _ => TwoSeries, Culture = System.Globalization.CultureInfo.InvariantCulture, DataLayoutEditable = false };

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) => Current = (ChartDefinition)change(Current);
    }

    private static readonly TextCatalog Texts = new(UiLanguage.English);

    [Fact]
    public void A_title_that_only_named_the_type_follows_a_type_change_and_a_typed_title_stays()
    {
        var titles = new ChartTypeTitles(Texts);

        Assert.Equal("Column and line", titles.Retitled("Radar", ChartType.Radar, ChartType.ColumnLine));
        Assert.Equal("Sales 2026", titles.Retitled("Sales 2026", ChartType.Radar, ChartType.ColumnLine));
    }

    [Fact]
    public Task The_series_section_keeps_showing_the_series_just_changed() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var sections = new ChartFormatSections(new ChartSettingsMapper(), new ChartFamilyCatalog(), Texts);
        var target = new Target(new ChartDefinition { Id = "c", Type = ChartType.ColumnLine, SourceSheet = string.Empty, SourceRange = string.Empty });

        var editor = Editor(sections, target);
        editor.Choose(1);
        editor.GetLogicalDescendants().OfType<CheckBox>().First().IsChecked = true;

        Assert.True(target.Current.SeriesFormat(1).SecondaryAxis);
        Assert.Equal(1, Editor(sections, target).Shown);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private static ChartSeriesFormatEditor Editor(ChartFormatSections sections, Target target) =>
        sections.Sections(target).First(section => section.Key == "chartSeries").Build().GetLogicalDescendants().OfType<ChartSeriesFormatEditor>().Single();
}
