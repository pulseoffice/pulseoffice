using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round366NonlinearBindingTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private static SheetCell At(string a1) => CellAddress.TryParseA1(a1, out var address) ? new SheetCell(0, address) : throw new ArgumentException(a1);

    [Fact]
    public void Kept_values_meet_a_binding_constraint_exactly()
    {
        var (_, engine) = fixture.CreateWorkbook();
        engine.SetValue(At("A1"), CellValue.Number(1));
        engine.SetValue(At("A2"), CellValue.Number(1));
        engine.SetFormula(At("B1"), "=3*A1+2*A2");
        engine.SetFormula(At("C1"), "=A1+A2");
        engine.SetFormula(At("C2"), "=A1+3*A2");

        var outcome = SolverKit.Create().Solve(engine, new SolverRequest
        {
            Objective = At("B1"),
            Variables = [At("A1"), At("A2")],
            Goal = SolverGoal.Maximum,
            Method = SolverMethod.Nonlinear,
            Constraints = [new(At("C1"), ConstraintOperator.LessOrEqual, 4), new(At("C2"), ConstraintOperator.LessOrEqual, 6) { Source = 1 }],
            Options = new SolverOptions { RandomSeed = 7 },
        }, ct: TestContext.Current.CancellationToken);

        Assert.True(outcome.Variables[0] + outcome.Variables[1] <= 4 + 1e-12, string.Join(";", outcome.Variables));
        Assert.Equal(12, outcome.Objective, 10);
    }
}
