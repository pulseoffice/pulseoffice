using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.UI.DataDialogs;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round346GoalSeekFormulaTests
{
    [Theory]
    [InlineData("=SUM(A1;B1)")]
    [InlineData("SUM(A1;B1)")]
    public void The_goal_seek_formula_is_shown_once_prefixed_and_in_the_interface_language(string stored)
    {
        var cells = new SketchCells(new TextCatalog(UiLanguage.German), new FormulaLocalization(new FormulaParser(), new FunctionNameVocabulary()));

        Assert.Equal("=SUMME(A1;B1)", cells.ShownFormula(stored));
    }
}
