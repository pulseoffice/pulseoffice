using PulseOffice.Sheets.Pivot;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class PivotValuesEntryTests
{
    private static PivotLayoutModel Model()
    {
        var model = new PivotLayoutModel(["Region", "City", "Amount", "Pieces"]);
        model.Place(0, PivotArea.Row);
        model.Place(1, PivotArea.Row);
        model.Place(2, PivotArea.Value);
        return model;
    }

    [Fact]
    public void The_values_entry_appears_with_the_second_value_and_moves_like_a_field()
    {
        var model = Model();
        Assert.DoesNotContain(PivotLayoutModel.ValuesEntry, model.Shown(PivotArea.Column));

        model.Place(3, PivotArea.Value);
        Assert.Equal([PivotLayoutModel.ValuesEntry], model.Shown(PivotArea.Column));

        var changes = 0;
        model.Changed += (_, _) => changes++;
        model.PlaceShown(PivotLayoutModel.ValuesEntry, PivotArea.Row, 1);

        Assert.Equal([0, PivotLayoutModel.ValuesEntry, 1], model.Shown(PivotArea.Row));
        Assert.Equal((PivotValuesAxis.Row, 1), (model.Options.ValuesAxis, model.Options.ValuesPosition));

        model.PlaceShown(0, PivotArea.Row, 2);

        Assert.Equal([PivotLayoutModel.ValuesEntry, 1, 0], model.Shown(PivotArea.Row));
        Assert.Equal(2, changes);

        model.PlaceShown(PivotLayoutModel.ValuesEntry, PivotArea.Filter, 0);
        Assert.Equal(2, changes);
    }
}
