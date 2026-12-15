using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class CancelledRecalculationTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Fact]
    public void A_cancelled_full_recalculation_stops_and_a_later_one_completes()
    {
        var (_, engine) = fixture.CreateWorkbook();
        Assert.True(CellAddress.TryParseA1("A1", out var a1));
        Assert.True(CellAddress.TryParseA1("A2", out var a2));
        engine.SetValue(new SheetCell(0, a1), CellValue.Number(2));
        engine.SetFormula(new SheetCell(0, a2), "=A1*3");
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.Throws<OperationCanceledException>(() => engine.RecalculateAllObserving(source.Token));

        engine.RecalculateAll();
        Assert.Equal(6, engine.GetValue(new SheetCell(0, a2)).AsNumber());
    }
}
