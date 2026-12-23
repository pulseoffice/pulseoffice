using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Editing;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round395LabelPageTests
{
    [Fact]
    public void A_full_sheet_of_labels_takes_one_page()
    {
        var fixture = new LayoutFixture();
        var sheet = fixture.Services.GetRequiredService<ILabelSheets>().Sheets.First(candidate => candidate.Name == "Avery L7160");
        var labels = fixture.Services.GetRequiredService<ILabels>().Build(new LabelRequest("Anna Rossi", sheet, LabelLayout.FullPage));

        Assert.Single(fixture.Engine.Layout(labels).Pages);
    }
}
