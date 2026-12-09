using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class FrozenPaneViewportTests
{
    private static GridViewport Viewport(Workbook workbook)
    {
        var engine = new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var viewport = new GridViewport(engine, DesignTokens.For(InterfaceDensity.Compact), 0, () => new Size(1200, 800), new PulseOffice.Sheets.UI.Outline.OutlineGutter());
        viewport.FreezePanes(1, 0);
        viewport.Scroll = new Vector(0, 5000);
        return viewport;
    }

    [Fact]
    public void Going_to_a_cell_of_the_frozen_rows_scrolls_the_pane_back_to_the_top()
    {
        var viewport = Viewport(Workbook.CreateDefault());

        viewport.EnsureVisible(CellAddress.First);

        Assert.Equal(0, viewport.Scroll.Y);
    }

    [Fact]
    public void An_object_of_the_scrolled_pane_is_clipped_and_hit_only_below_the_frozen_rows()
    {
        var workbook = Workbook.CreateDefault();
        var placed = new PlacedObject { Id = "s", Anchor = new CellAddress(150, 0), Content = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle } };
        workbook.Sheets[0].Objects.Add(placed);
        var viewport = Viewport(workbook);
        var bounds = viewport.BoundsOf(placed);
        var frozenBottom = viewport.ScrollableArea().Y;
        viewport.Scroll = new Vector(0, viewport.Scroll.Y + bounds.Y - frozenBottom + 5);
        bounds = viewport.BoundsOf(placed);

        Assert.True(bounds.Y < frozenBottom);
        Assert.Equal(frozenBottom, viewport.ObjectClip(placed).Y);
        Assert.False(viewport.ShowsObjectAt(placed, new Point(bounds.X + 5, frozenBottom - 1)));
        Assert.True(viewport.ShowsObjectAt(placed, new Point(bounds.X + 5, frozenBottom + 1)));
    }

    [Fact]
    public void A_split_survives_the_next_frame_and_freezing_replaces_it()
    {
        var viewport = Viewport(Workbook.CreateDefault());
        viewport.FreezePanes(0, 0);

        viewport.SplitPanes(3, 2);
        viewport.ApplyFrozenPanes();

        Assert.True(viewport.Geometry.PanesAreSplit);
        Assert.Equal((3, 2), (viewport.Geometry.FrozenRows, viewport.Geometry.FrozenColumns));

        viewport.FreezePanes(1, 0);
        Assert.False(viewport.Geometry.PanesAreSplit);
    }
}
