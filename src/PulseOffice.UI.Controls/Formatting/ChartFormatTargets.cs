using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts;

namespace PulseOffice.UI.Controls.Formatting;

public interface IChartFormatTarget : IFormatTarget
{
    ChartEditSource? ChartSource { get; }
}

public interface IChartPartFocus
{
    void Point(ChartDefinition chart, Rect bounds, Point point);

    string? Take();
}

public sealed class ChartPartFocus(IFormatPanelRequests requests, ChartRenderer? renderer = null) : IChartPartFocus
{
    public const string TypeSection = "chartType";

    private readonly ChartRenderer _renderer = renderer ?? new ChartRenderer();
    private string? _pending;

    public void Point(ChartDefinition chart, Rect bounds, Point point)
    {
        _pending = Section(_renderer.PartAt(chart, bounds, point));
        requests.Request(_pending);
    }

    public string? Take()
    {
        var pending = _pending;
        _pending = null;
        return pending;
    }

    public string Section(ChartPart part) => part switch
    {
        ChartPart.Title => "chartTitles",
        ChartPart.Legend => "chartLegend",
        ChartPart.CategoryAxis or ChartPart.ValueAxis => "chartAxes",
        ChartPart.Plot => "chartSeries",
        _ => TypeSection,
    };
}
