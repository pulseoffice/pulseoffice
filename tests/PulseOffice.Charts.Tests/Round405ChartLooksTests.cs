using Xunit;

namespace PulseOffice.Charts.Tests;

public sealed class Round405ChartLooksTests
{
    private readonly ChartSettingsMapper _mapper = new();
    private readonly ChartLooks _looks = new();

    private static ChartDefinition Inline() => new()
    {
        Id = "c",
        Type = ChartType.Column,
        SourceSheet = string.Empty,
        SourceRange = string.Empty,
        InlineData = new ChartData(["Jan", "Feb", "Mar"], [new ChartSeries("North", [1, 2, 3]), new ChartSeries("South", [4, 5, 6])]),
    };

    [Fact]
    public void A_whole_series_colour_and_a_colour_scheme_become_series_colours()
    {
        var chart = Inline();
        var coloured = _mapper.Apply(chart, _mapper.From(chart) with { SeriesColors = [null, "#123456"] });
        Assert.Equal("#123456", coloured.ExplicitSeriesColor(1));
        Assert.Null(coloured.ExplicitSeriesColor(0));

        var scheme = _looks.Schemes.Single(item => item.Key == "green");
        var schemed = _mapper.Apply(coloured, _looks.Coloured(_mapper.From(coloured), scheme, 2));
        Assert.Equal([scheme.Colours[0], scheme.Colours[1]], schemed.SeriesColors!);
    }

    [Fact]
    public void A_style_sets_grid_labels_legend_and_series_lines()
    {
        var chart = Inline();
        var style = _looks.Styles.Single(item => item.Key == "bold");
        var styled = _mapper.Apply(chart, _looks.Styled(_mapper.From(chart), style, 2));
        Assert.Equal(LegendPosition.Top, styled.Legend);
        Assert.Equal(3, styled.SeriesFormat(1).LineWidthPoints);
        Assert.Equal(MarkerSymbol.Circle, styled.SeriesFormat(0).Marker);
    }

    [Fact]
    public void Switching_rows_and_columns_transposes_inline_data_and_back()
    {
        var chart = Inline();
        var switched = _mapper.Apply(chart, _looks.Switched(_mapper.From(chart)));
        Assert.False(switched.SeriesInColumns);
        Assert.Equal(["North", "South"], switched.InlineData!.Categories);
        Assert.Equal(["Jan", "Feb", "Mar"], switched.InlineData.Series.Select(series => series.Name));
        Assert.Equal([2.0, 5.0], switched.InlineData.Series[1].Values);

        var back = _mapper.Apply(switched, _looks.Switched(_mapper.From(switched)));
        Assert.Equal(chart.InlineData!.Categories, back.InlineData!.Categories);
        Assert.True(back.SeriesInColumns);
    }
}
