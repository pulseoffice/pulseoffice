using PulseOffice.Document.Tables;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round367CellFormulaFieldTests
{
    private readonly DocxCellFormulas _formulas = new(new TableFormulaParser(), new CanonicalFormulaSyntax());

    [Fact]
    public void A_cell_that_already_holds_its_formula_field_gets_no_second_one()
    {
        var cell = new W.TableCell(new W.Paragraph(new W.SimpleField(new W.Run(new W.Text("65"))) { Instruction = " =SUM(ABOVE) " }));

        _formulas.Write(cell, "=SUM(ABOVE)");

        Assert.Single(cell.Descendants<W.SimpleField>());
    }

    [Fact]
    public void A_cell_without_a_field_gets_one_around_its_value()
    {
        var cell = new W.TableCell(new W.Paragraph(new W.Run(new W.Text("65"))));

        _formulas.Write(cell, "=SUM(ABOVE)");

        var field = Assert.Single(cell.Descendants<W.SimpleField>());
        Assert.Equal("65", field.InnerText);
    }
}
