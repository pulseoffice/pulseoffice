using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round366HintTextsTests
{
    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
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
