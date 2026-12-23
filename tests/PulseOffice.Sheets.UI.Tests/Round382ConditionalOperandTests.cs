using System.Globalization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Conditional;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round382ConditionalOperandTests
{
    private readonly ConditionalRuleCatalog _catalog = new();
    private readonly ConditionalRuleCompletion _completion;
    private readonly CellRange _range = new(new CellAddress(2, 1), new CellAddress(6, 1));

    public Round382ConditionalOperandTests() =>
        _completion = new ConditionalRuleCompletion(_catalog, new FormulaLocalization(new FormulaParser(), new FunctionNameVocabulary()), new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")));

    [Fact]
    public void A_typed_formula_operand_becomes_a_canonical_comparison_formula()
    {
        var rule = _catalog.Default(ConditionalRuleKind.CellValue, _range) with { Operator = ConditionOperator.GreaterThan };

        var built = _completion.Compared(rule, [_completion.Operand("=MEDIA($B$3:$B$7)*0,5")], "it");

        Assert.Equal("=B3>AVERAGE($B$3:$B$7)*0.5", built.Formula);
        Assert.Empty(built.Operands);
    }

    [Fact]
    public void A_typed_number_is_read_with_the_interface_locale()
    {
        Assert.Equal("1000.5", _completion.Operand("1.000,5"));
        Assert.Equal("1000,5", _completion.Shown("1000.5"));
    }
}
