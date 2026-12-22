using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round350MultipleOperationsTests
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private static SheetCell At(string a1) => CellAddress.TryParseA1(a1, out var address) ? new SheetCell(0, address) : throw new ArgumentException(a1);

    [Fact]
    public void A_column_input_table_is_written_as_live_formulas_and_its_summary_counts_the_written_cells()
    {
        var workbook = Workbook.CreateDefault();
        var engine = Engines.Create(workbook);
        engine.SetValue(At("B30"), CellValue.Number(3));
        engine.SetFormula(At("C30"), "=B30*10");
        engine.SetFormula(At("F30"), "=C30");
        for (var value = 1; value <= 3; value++) engine.SetValue(At($"E{30 + value}"), CellValue.Number(value));
        var target = new CellRange(At("E30").Address, At("F33").Address);
        var operations = new MultipleOperations();
        var previewer = new EngineMultipleOperationsPreviewer(
            operations, new SheetReferenceReader(new SheetRangeReferences()), new SketchCells(new TextCatalog(UiLanguage.English)), engine, 0, target);
        var request = previewer.Request(new MultipleOperationsChoice("F30", string.Empty, "B30"))!;

        var formulas = operations.Formulas(workbook.Sheets[0], request);
        foreach (var (address, formula) in formulas) engine.SetFormula(new SheetCell(0, address), formula);

        Assert.Equal(3, formulas.Count);
        Assert.Contains("3", previewer.Preview(new MultipleOperationsChoice("F30", string.Empty, "B30")).Summary, StringComparison.Ordinal);
        Assert.Equal(20, engine.GetValue(At("F32")).AsNumber());
        engine.SetFormula(At("C30"), "=B30*100");
        Assert.Equal(200, engine.GetValue(At("F32")).AsNumber());
        Assert.Equal(3, engine.GetValue(At("B30")).AsNumber());
    }
}
