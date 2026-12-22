using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.GridParts.Painting;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round346TraceAndScenarioTests
{
    [Fact]
    public void A_range_of_precedents_counts_as_one_drawn_arrow()
    {
        var target = new CellAddress(6, 1);
        var arrows = Enumerable.Range(1, 5).Select(row => new TraceArrow(new CellAddress(row, 1), target, TraceKind.Precedent));

        Assert.Single(new TraceRuns().Group(arrows));
    }

    [Fact]
    public void The_scenario_form_explains_its_fields_not_the_panel()
    {
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

        Assert.NotEqual(texts["scenarios.explanation"], texts["scenarios.form.explanation"]);
    }
}
