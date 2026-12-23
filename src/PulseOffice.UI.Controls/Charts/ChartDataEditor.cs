using System.Globalization;
using Avalonia.Controls;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Charts;

public interface IChartDataEditor
{
    Task<ChartData?> EditAsync(ChartDefinition chart, ChartData data, CultureInfo culture, CancellationToken ct = default);

    ChartDataGrid Grid(ChartData data, CultureInfo culture);

    ChartDefinition Apply(ChartDefinition chart, ChartData data);
}

public sealed class ChartDataEditor(IDialogService dialogs, ITextCatalog texts, IChartDataText text, ChartRenderer renderer, ISystemClipboardText? clipboard = null) : IChartDataEditor
{
    public ChartDataGrid Grid(ChartData data, CultureInfo culture) => new(data, culture, new ChartDataGridServices(texts, text, clipboard));

    public Task<ChartData?> EditAsync(ChartDefinition chart, ChartData data, CultureInfo culture, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(chart);
        var view = new ChartDataEditorView(Grid(data, culture), new ChartPreview(renderer, culture), chart, texts);
        return dialogs.ShowAsync<ChartData>(view, new DialogOptions { TitleKey = "dialog.chartData.title", PreferredWidth = 860, PreferredHeight = 560 }, ct);
    }

    public ChartDefinition Apply(ChartDefinition chart, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(data);
        return chart with { InlineData = data, SeriesNames = null };
    }
}

public sealed class ChartDataEditorView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly ChartDataGrid _grid;

    public ChartDataEditorView(ChartDataGrid grid, ChartPreview preview, ChartDefinition chart, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(chart);
        var layout = new Grid().SizedColumns("*,320");
        var frame = new LandscapeBox { Child = new RoundedFrame(preview, m => m.RadiusSoft) };
        frame.Sized(LandscapeBox.MarginProperty, m => new Avalonia.Thickness(m.SpacingMedium, 0, 0, 0));
        Grid.SetColumn(frame, 1);
        layout.Children.Add(grid);
        layout.Children.Add(frame);
        Content = layout;
        void Show() => preview.Show(chart with { SeriesNames = null }, grid.Data);
        grid.Changed += (_, _) => Show();
        Show();
        Footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["prompt.confirm"], () => Completed?.Invoke(this, _grid.Data), primary: true);
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public ChartDataGrid DataGrid => _grid;
}
