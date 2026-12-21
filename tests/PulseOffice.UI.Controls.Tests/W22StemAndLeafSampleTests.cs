using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class W22StemAndLeafSampleTests
{
    [Fact]
    public void The_stem_and_leaf_thumbnail_shows_several_stems()
    {
        IChartSampleData samples = new ChartSampleData(new TextCatalog(UiLanguage.English));

        var display = new ChartFields().StemAndLeaf([.. samples.For(ChartFamily.Statistical, ChartType.StemAndLeaf).Series[0].Values]);

        Assert.True(display.Rows.Count >= 4);
        Assert.Equal(6, samples.For(ChartFamily.Statistical, ChartType.Histogram).Series[0].Values.Count);
    }
}
