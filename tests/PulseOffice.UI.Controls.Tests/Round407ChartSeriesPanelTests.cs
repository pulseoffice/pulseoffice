using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round407ChartSeriesPanelTests
{
    [Fact]
    public Task Series_colour_reads_automatic_and_horizontal_error_bars_only_for_xy_charts() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var editor = new ChartSeriesFormatEditor(new ChartEditorFields(texts, System.Globalization.CultureInfo.InvariantCulture), null, ["Vendite"]);
        var window = new Window { Content = editor };
        window.Show();

        Assert.Contains(editor.GetLogicalDescendants().OfType<TextBlock>(), block => block.Text == texts["colour.automatic"]);
        Assert.DoesNotContain(editor.GetLogicalDescendants().OfType<TextBlock>(), block => block.Text == texts["colour.none"]);
        editor.ShowFor(ChartType.Column);
        Assert.False(editor.OffersHorizontalErrorBars);
        editor.ShowFor(ChartType.Scatter);
        Assert.True(editor.OffersHorizontalErrorBars);
        window.Close();
    }, CancellationToken.None);
}
