using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round384TableCellLookBoldTests
{
    private readonly IDeckTableCellShapes _shapes = new DeckTableCellShapes();

    private static readonly TableCellShapeLook Header = new(TableCellLook.Plain with { Bold = true }, CellVerticalAlign.Top, 14);

    [Fact]
    public void Text_typed_into_an_empty_header_cell_keeps_the_look_bold_without_an_explicit_value()
    {
        var empty = new TableCellText(0, 0, [new TableCellParagraph([new TableTextRun(string.Empty)])]);
        var shape = _shapes.Shape("t#cell", empty, Header);
        Assert.True(shape.Style.Text.Bold);

        var cell = _shapes.Cell(shape with { Text = "h1", Runs = [new ShapeTextRun("h1")] }, empty, Header);

        Assert.Null(cell.Paragraphs.Single().Runs.Single().Bold);
    }

    [Fact]
    public void A_cell_with_text_keeps_its_own_runs_and_a_plain_base_style()
    {
        var cell = new TableCellText(0, 0, [new TableCellParagraph([new TableTextRun("x") { Bold = false }])]);

        var shape = _shapes.Shape("t#cell", cell, Header);

        Assert.False(shape.Style.Text.Bold);
        Assert.False(shape.Runs!.Single().Bold);
    }
}
