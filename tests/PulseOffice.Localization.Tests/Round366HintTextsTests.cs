using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round366HintTextsTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Solver_and_scenario_hints_match_their_controls(UiLanguage language)
    {
        var texts = new TextCatalog(language);
        var english = new TextCatalog(UiLanguage.English);

        Assert.DoesNotContain(":", texts["analysis.constraint.empty"], StringComparison.Ordinal);
        Assert.DoesNotContain("✕", texts["scenarios.explanation"], StringComparison.Ordinal);
        Assert.Contains("✓", texts["scenarios.explanation"], StringComparison.Ordinal);
        Assert.NotEqual(english["status.analysis.solver"], english["status.analysis.solverSettled"]);
    }
}
