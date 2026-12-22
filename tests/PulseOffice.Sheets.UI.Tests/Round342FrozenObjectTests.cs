using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342FrozenObjectTests
{
    [Fact]
    public void An_object_anchored_in_a_frozen_row_scrolls_away_below_the_frozen_band()
    {
        var workbook = Workbook.CreateDefault();
        var placed = new PlacedObject
        {
            Id = "c", Anchor = new CellAddress(0, 4), Size = new DocumentSize(Twip.FromPoints(200), Twip.FromPoints(200)),
            Content = new ShapeObject { Id = "c", Shape = ShapeKind.Rectangle },
        };
        workbook.Sheets[0].Objects.Add(placed);
        var engine = new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var viewport = new GridViewport(engine, 0, () => new Size(1200, 800), new PulseOffice.Sheets.UI.Outline.OutlineGutter());
        viewport.FreezePanes(1, 0);
        viewport.Scroll = new Vector(0, 5000);

        var frozenBottom = viewport.ScrollableArea().Y;
        var pane = Assert.Single(viewport.ObjectPanes(placed));

        Assert.Equal(frozenBottom, pane.Clip.Bottom);
        Assert.False(viewport.ShowsObjectAt(placed, new Point(pane.Bounds.X + 5, frozenBottom + 40)));
    }
}
