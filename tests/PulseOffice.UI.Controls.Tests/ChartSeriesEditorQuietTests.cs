using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ChartSeriesEditorQuietTests
{
    [Fact]
    public Task Showing_a_series_is_no_edit_and_choosing_its_type_is_one() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        ChartSeriesFormat[] formats = [new() { LineWidthPoints = 2.255555, Trendline = new ChartTrendline(TrendlineKind.Linear) }, new() { ErrorBars = new ChartErrorBars(ErrorBarKind.Percentage, 5) }];
        var editor = new ChartSeriesFormatEditor(new ChartEditorFields(new TextCatalog(UiLanguage.English), System.Globalization.CultureInfo.InvariantCulture),
            formats, ["A", "B"], ["#112233", null], [ChartType.StackedColumn, ChartType.Line]);
        editor.ShowFor(ChartType.ColumnLine);
        var changes = 0;
        editor.Changed += (_, _) => changes++;
        var window = new Window { Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        editor.Choose(1);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, changes);
        editor.ChooseType(ChartType.Area);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, changes);
        Assert.Equal([ChartType.StackedColumn, ChartType.Area], editor.Types!);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void Settings_with_the_same_lists_leave_the_chart_equal()
    {
        var chart = new ChartDefinition
        {
            Id = "c", Type = ChartType.ColumnLine, SourceSheet = "S", SourceRange = "A1:C3", SeriesColors = ["#112233", null], SeriesTypes = [ChartType.Column, ChartType.Line],
        };
        var mapper = new ChartSettingsMapper();
        var settings = mapper.From(chart);

        Assert.Equal(chart, mapper.Apply(chart, settings with { SeriesColors = [.. settings.SeriesColors!], SeriesTypes = [.. settings.SeriesTypes!] }));
    }
}
