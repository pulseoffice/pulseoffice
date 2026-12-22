using PulseOffice.Sheets.Pivot;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round358PivotStarterTests
{
    [Fact]
    public void A_new_pivot_never_sums_an_identifier_column()
    {
        var model = new PivotLayoutModel(["id", "region", "total"]);

        new PivotStarterLayout().Seed(model, column => column != 1);

        Assert.Equal(PivotArea.Value, model.AreaOf(2));
        Assert.NotEqual(PivotArea.Value, model.AreaOf(0));
        Assert.Equal(PivotArea.Row, model.AreaOf(1));
    }
}
