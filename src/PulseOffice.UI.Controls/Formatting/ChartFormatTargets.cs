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

    ChartAxisRole? Axis => null;

    int? Series => null;

    void Point(ChartDefinition chart, ChartData data, Rect bounds, Point point) => Point(chart, bounds, point);
}

public sealed class ChartPartFocus(IFormatPanelRequests requests, ChartRenderer? renderer = null, IInlineChartData? inline = null) : IChartPartFocus
{
    public const string TypeSection = "chartType";

    private readonly ChartRenderer _renderer = renderer ?? new ChartRenderer();
    private string? _pending;

    public void Point(ChartDefinition chart, Rect bounds, Point point)
    {
        if (inline is not null) Point(chart, inline.For(chart), bounds, point);
        else Focus(new ChartHit(_renderer.PartAt(chart, bounds, point)));
    }

    public void Point(ChartDefinition chart, ChartData data, Rect bounds, Point point) =>
        Focus(_renderer.HitAt(chart, data, bounds, point, System.Globalization.CultureInfo.CurrentCulture));

    private void Focus(ChartHit hit)
    {
        Axis = hit.Part switch
        {
            ChartPart.CategoryAxis => ChartAxisRole.Category,
            ChartPart.ValueAxis => ChartAxisRole.Value,
            _ => null,
        };
        Series = hit.Part is ChartPart.Plot or ChartPart.Legend ? hit.Series : null;
        _pending = Section(hit.Part is ChartPart.Legend && hit.Series is not null ? ChartPart.Plot : hit.Part);
        requests.Request(_pending);
    }

    public int? Series { get; private set; }

    public ChartAxisRole? Axis { get; private set; }

    public string? Take()
    {
        var pending = _pending;
        _pending = null;
        if (pending is not null) return pending;
        Axis = null;
        Series = null;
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
