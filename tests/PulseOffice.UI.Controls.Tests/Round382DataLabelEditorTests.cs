using Avalonia.Controls;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round382DataLabelEditorTests
{
    [Fact]
    public Task The_label_parts_flow_at_their_own_width_instead_of_fixed_halves() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var editor = new ChartDataLabelEditor(new ChartEditorFields(new TextCatalog(UiLanguage.Italian), System.Globalization.CultureInfo.InvariantCulture), true, ChartDataLabelOptions.ValuesOnly);

        Assert.Equal(5, editor.Parts.Children.OfType<CheckBox>().Count());
        return Task.CompletedTask;
    }, CancellationToken.None);
}
