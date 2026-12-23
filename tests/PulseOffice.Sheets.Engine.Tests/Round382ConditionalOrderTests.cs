using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round382ConditionalOrderTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Theory]
    [InlineData(ConditionOperator.GreaterThan, false)]
    [InlineData(ConditionOperator.LessThan, true)]
    public void A_number_sorts_before_any_text_operand(ConditionOperator op, bool matches)
    {
        var sheet = new Worksheet("S");
        sheet.SetValue(CellAddress.First, CellValue.Number(10));
        sheet.ConditionalRules.Add(new ConditionalRule
        {
            Range = CellRange.Single(CellAddress.First),
            Operator = op,
            Operands = ["abc"],
            Style = new CellStyle { BackgroundHex = "#FF0000" },
        });

        Assert.Equal(matches, !new ConditionalFormattingEvaluator(fixture.Evaluator).Evaluate(sheet, CellAddress.First).IsEmpty);
    }
}
