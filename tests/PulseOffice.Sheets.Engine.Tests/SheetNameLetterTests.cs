using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class SheetNameLetterTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Theory]
    [InlineData("हिन्दी")]
    [InlineData("ตัวเลขที่")]
    [InlineData("گزارش\u200Cها")]
    [InlineData("Dati")]
    public void A_name_with_combining_marks_needs_no_quotes(string name)
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        workbook.AddSheet(name);
        engine.SetValue(new SheetCell(1, new CellAddress(0, 0)), CellValue.Number(7));

        foreach (var (row, reference) in new[] { $"{name}.A1", $"{name}!A1", $"'{name}'.A1" }.Index())
        {
            var cell = new SheetCell(0, new CellAddress(row, 1));
            engine.SetFormula(cell, "=" + reference);
            Assert.Equal(CellValue.Number(7), engine.GetValue(cell));
        }

        Assert.Equal($"{name}!A1", new SheetNameQuoting().Displayed(name, "A1"));
        Assert.True(new DefinedNameRules().IsValid(name));
    }

    [Theory]
    [InlineData("हिन्दी", "'हिन्दी'")]
    [InlineData("Dati", "Dati")]
    public void Files_keep_the_quotes(string name, string written) => Assert.Equal(written, new SheetNameQuoting().QuotedInFile(name));

    [Theory]
    [InlineData("a b")]
    [InlineData("2024")]
    [InlineData("a-b")]
    [InlineData("\u0947a")]
    public void Other_names_are_quoted(string name) => Assert.Equal($"'{name}'!A1", new SheetNameQuoting().Displayed(name, "A1"));
}
