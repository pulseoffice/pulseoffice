using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round388SlideSizeContentTests
{
    private static readonly DocumentRect Frame = new(Twip.Zero, Twip.Zero, Twip.FromCentimeters(10), Twip.FromCentimeters(4));

    [Fact]
    public void Table_cells_and_group_children_scale_with_the_slide()
    {
        var table = new ObjectElement
        {
            Id = "t", Bounds = Frame,
            Content = new DataTableObject
            {
                Id = "t",
                Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new DataSnapshot { Columns = [new DataColumn("a", DataValueKind.Text)], Rows = [] },
                CellFormats = [new TableCellFormat(TableCellFormat.HeaderRow, 0, CellVerticalAlign.Top) { Look = new TableCellLook { FontSize = 20 } }],
            },
        };
        var group = new ObjectElement
        {
            Id = "g", Bounds = Frame,
            Content = new ShapeGroupObject { Id = "g", Children = [new GroupChild(new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle, Style = new ShapeStyle { Text = new ShapeTextStyle { Size = 20 } } }, 0, 0, 1, 1)] },
        };
        var resize = new SlideResize();

        var fittedTable = (DataTableObject)((ObjectElement)resize.Fit(table, SlideSize.Widescreen, SlideSize.Standard)).Content;
        var fittedGroup = (ShapeGroupObject)((ObjectElement)resize.Fit(group, SlideSize.Widescreen, SlideSize.Standard)).Content;

        Assert.Equal(15, fittedTable.CellFormats[0].Look!.FontSize);
        Assert.Equal(15, ((ShapeObject)fittedGroup.Children[0].Content).Style.Text.Size);
    }

    [Fact]
    public void Layout_placeholders_scale_their_text_with_the_slide()
    {
        var master = new MasterFactory().CreateStandard(new ThemeCatalog().Default);
        var before = master.Layouts[0].Placeholders[0].Seed.FontSize;

        var fitted = new SlideResize().Fit(master, SlideSize.Widescreen, SlideSize.Standard);

        Assert.True(fitted.Layouts[0].Placeholders[0].Seed.FontSize < before);
    }
}
