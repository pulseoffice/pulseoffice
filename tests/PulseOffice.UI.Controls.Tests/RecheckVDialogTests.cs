using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RecheckVDialogTests
{
    private readonly TextCatalog _texts = new(UiLanguage.English);

    private static void Pump(Window window)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        Dispatcher.UIThread.RunJobs();
    }

    private ChartSettings? Reopened(ChartDefinition chart, Action<ChartPickerView>? edit = null)
    {
        var mapper = new ChartSettingsMapper();
        var request = new ChartPickerRequest
        {
            Mode = ChartPickerMode.Edit,
            Settings = mapper.From(chart),
            Culture = CultureInfo.InvariantCulture,
            Data = _ => new ChartData(["North", "South"], [new ChartSeries("Units", [4, 7])]),
            RangeValidator = text => text.Contains(':', StringComparison.Ordinal),
            SeriesRanges = new ChartSeriesRangeEditing(_ => [new ChartSeriesSource(null, "Data.B2:B3", null)], text => text.Trim(), null),
        };
        var view = new ChartPickerView(request, new ChartPickerServices(
            new ChartFamilyCatalog(), new ChartRecommender(), new ChartSampleData(_texts), new ChartRenderer(_texts), mapper, new IconCatalog(), _texts));
        ChartSettings? answer = null;
        view.Completed += (_, result) => answer = result as ChartSettings;
        var window = new Window { Width = 1100, Height = 700, Content = new StackPanel { Children = { view.Footer!, view } } };
        window.Show();
        try
        {
            Pump(window);
            edit?.Invoke(view);
            Pump(window);
            var apply = view.Footer!.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary") || button.IsDefault);
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return answer;
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public Task Reopening_the_chart_editor_keeps_the_series_ranges() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        IReadOnlyList<ChartSeriesSource> stored = [new(null, "Other.C5:C9", "Other.A5:A9")];
        var chart = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = "Data", SourceRange = "A1:B3" };

        Assert.Equal(stored, Reopened(chart with { SeriesSources = stored })!.SeriesSources);
        Assert.Null(Reopened(chart)!.SeriesSources);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_new_source_range_still_replaces_the_series_ranges() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var chart = new ChartDefinition
        {
            Id = "c", Type = ChartType.Column, SourceSheet = "Data", SourceRange = "A1:B3", SeriesSources = [new(null, "Other.C5:C9", null)],
        };

        var answer = Reopened(chart, view =>
        {
            var tabs = view.GetVisualDescendants().OfType<PulseOffice.UI.Controls.Tabs.PageTabStrip>().Single();
            tabs.Select(4);
            Dispatcher.UIThread.RunJobs();
            view.GetLogicalDescendants().OfType<TextBox>().First(box => box.Text == "A1:B3").Text = "A1:B9";
        });

        Assert.Equal("A1:B9", answer!.SourceRange);
        Assert.Null(answer.SeriesSources);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Growing : UserControl, IDialogFooterOwner
    {
        public Control? Footer { get; } = new DialogFooter().WithCancel("Cancel", () => { });
    }

    [Theory]
    [InlineData(700, true)]
    [InlineData(3000, true)]
    [InlineData(3000, false)]
    public Task A_dialog_that_grows_keeps_its_footer_inside_the_window(double grown, bool direct) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new DialogHost();
        host.Use(new IconCatalog(), _texts);
        var window = new Window { Width = 1000, Height = 800, Content = host };
        window.Show();
        try
        {
            var body = new Border { Height = 200 };
            var content = new Growing { Content = new PulseOffice.UI.Controls.Dialogs.DialogScroller(body) };
            _ = host.ShowAsync<object>(content, new DialogOptions { TitleKey = "prompt.confirm" });
            Pump(window);
            var opened = host.PinnedTop;
            if (!direct)
            {
                body.Height = 560;
                Pump(window);
            }
            body.Height = grown;
            Pump(window);

            var footer = content.Footer!;
            var bottom = footer.TranslatePoint(new Point(0, footer.Bounds.Height), host)!.Value.Y;
            Assert.True(opened > 100);
            Assert.True(bottom <= host.Bounds.Height, $"{bottom} > {host.Bounds.Height}");
            var shell = footer.GetVisualAncestors().OfType<ScrollViewer>().Last();
            Assert.True(shell.Extent.Height <= shell.Viewport.Height + 0.5, $"{shell.Extent.Height} > {shell.Viewport.Height}");
        }
        finally
        {
            window.Close();
        }
        return Task.CompletedTask;
    }, CancellationToken.None);
}
