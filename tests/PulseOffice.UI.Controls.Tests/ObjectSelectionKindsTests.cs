using PulseOffice.Drawing.Shapes;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public class ObjectSelectionKindsTests
{
    [Fact]
    public void Shapes_and_nothing_map_to_their_kinds()
    {
        var kinds = new ObjectSelectionKinds();

        Assert.Equal(SelectionKind.None, kinds.KindOf(null));
        Assert.Equal(SelectionKind.Shape, kinds.KindOf(new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle }));
    }
}
