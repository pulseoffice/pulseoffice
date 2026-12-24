using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round403ChartSeriesOptionsTests
{
    private static T Named<T>(Control root, ITextCatalog texts, string key) where T : Control =>
        root.GetLogicalDescendants().OfType<T>().First(control => AutomationProperties.GetName(control) == texts[key]
            || control is ContentControl { Content: string content } && content == texts[key]);

    [Fact]
    public Task The_editor_sets_the_polynomial_order_equation_and_custom_error_ranges() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var editor = new ChartSeriesFormatEditor(new ChartEditorFields(texts, System.Globalization.CultureInfo.InvariantCulture), null, ["Vendite"]);
        var window = new Window { Content = editor };
        window.Show();

        Named<ComboBox>(editor, texts, "chart.trendline").SelectedIndex = 4;
        Named<TextBox>(editor, texts, "chart.trendline.order").Text = "4";
        Named<CheckBox>(editor, texts, "chart.trendline.equation").IsChecked = true;
        Named<ComboBox>(editor, texts, "chart.errorBars").SelectedIndex = 5;
        Named<TextBox>(editor, texts, "chart.errorBars.plusRange").Text = "Dati.D2:D6";
        Named<ComboBox>(editor, texts, "chart.errorBars.direction").SelectedIndex = 1;

        var format = editor.Formats[0];
        Assert.Equal(TrendlineKind.Polynomial, format.Trendline?.Kind);
        Assert.Equal(4, format.Trendline?.Order);
        Assert.True(format.Trendline?.DisplayEquation);
        Assert.Equal(ErrorBarKind.Custom, format.ErrorBars?.Kind);
        Assert.Equal("Dati.D2:D6", format.ErrorBars?.Plus?.Reference);
        Assert.Equal(ErrorBarDirection.Plus, format.ErrorBars?.Direction);
        window.Close();
    }, CancellationToken.None);
}
