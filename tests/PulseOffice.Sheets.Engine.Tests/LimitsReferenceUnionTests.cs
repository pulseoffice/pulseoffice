using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class LimitsReferenceUnionTests
{
    private static readonly IServiceProvider Services = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();

    private readonly ReferenceUnionText _unions = new();

    private static CellRange R(string text)
    {
        Assert.True(CellRange.TryParseA1(text, out var range));
        return range;
    }

    [Theory]
    [InlineData("=SUM((A1:B2;D4))", "=SUM(A1:B2~D4)")]
    [InlineData("=SUM(A1;D4)", "=SUM(A1;D4)")]
    [InlineData("=(A1;B2+1)", "=(A1~B2+1)")]
    [InlineData("=IF((A1);\"(x;y)\";{1;2})", "=IF((A1);\"(x;y)\";{1;2})")]
    [InlineData("=AREAS(('a;b'.A1;Name;C3))", "=AREAS('a;b'.A1~Name~C3)")]
    public void A_list_in_plain_brackets_is_a_union(string typed, string canonical) => Assert.Equal(canonical, _unions.ToOperator(typed));

    [Theory]
    [InlineData("=SUM(A1:B2~D4)", "=SUM((A1:B2;D4))")]
    [InlineData("=SUM((A1~D4);2)", "=SUM((A1;D4);2)")]
    [InlineData("=A1~INDEX(B1:B3;1)~'x ~'.C1+1", "=(A1;INDEX(B1:B3;1);'x ~'.C1)+1")]
    [InlineData("=\"~\"&A1", "=\"~\"&A1")]
    public void A_union_is_shown_as_a_list_in_brackets(string canonical, string shown) => Assert.Equal(shown, _unions.ToList(canonical));

    [Theory]
    [InlineData("en", "=AREAS((A1,B2:C3))")]
    [InlineData("it", "=AREE((A1;B2:C3))")]
    public void Unions_are_typed_and_shown_with_the_separator_of_the_language(string language, string typed)
    {
        var localization = Services.GetRequiredService<IFormulaLocalization>();
        var canonical = localization.ToCanonical(typed, language);

        Assert.Equal("=AREAS(A1~B2:C3)", canonical);
        Assert.Equal(typed, localization.ToDisplay(canonical, language));
    }

    [Fact]
    public void A_name_of_a_union_counts_in_functions_and_follows_inserted_rows()
    {
        var workbook = Workbook.CreateDefault();
        var engine = Services.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var sheet = workbook.Sheets[0].Name;
        workbook.DefineName(new DefinedName("Both", $"{sheet}.$A$1:$A$2~{sheet}.$C$2"));
        foreach (var cell in new[] { "A1", "A2", "C2" }) engine.SetValue(new SheetCell(0, R(cell).Start), CellValue.Number(2));
        engine.SetFormula(new SheetCell(0, R("E1").Start), "=SUM(Both)+AREAS(Both)*10");
        Assert.Equal(26, engine.GetValue(new SheetCell(0, R("E1").Start)).AsNumber());

        new SheetStructure().InsertRows(engine, 0, 1, 1);

        Assert.Equal("$A$1:$A$3 $C$3", string.Join(' ', _unions.Parts(workbook.FindName("Both")!.Expression).Select(part => part[(part.LastIndexOf('.') + 1)..])));
        Assert.Equal([R("A1:A3"), R("C3")], new SheetRangeReferences().ParseAreas(workbook, workbook.FindName("Both")!.Expression, 0)!.Areas);
    }

    [Fact]
    public void Aligned_areas_are_extracted_side_by_side_as_values()
    {
        var workbook = Workbook.CreateDefault();
        var engine = Services.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        engine.SetValue(new SheetCell(0, R("A1").Start), CellValue.Number(3));
        engine.SetFormula(new SheetCell(0, R("C1").Start), "=A1*2");

        var extracted = new SheetAreaExtract(new SheetClipboard()).Extract(workbook, workbook.Sheets[0], new RangeAreas().Aligned([R("A1:A2"), R("C1:C2")])!);

        Assert.Equal("A1:B2", extracted.Range.ToString());
        Assert.False(extracted.Sheet[R("B1").Start].HasFormula);
        Assert.Equal(6, extracted.Sheet.GetValue(R("B1").Start).AsNumber());
    }
}
