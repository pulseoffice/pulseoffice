using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ChartFieldPlaceholderTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task A_long_placeholder_in_a_narrow_box_ends_with_an_ellipsis_and_a_tip() => _session.Dispatch(() =>
    {
        var fields = new ChartEditorFields(new TextCatalog(UiLanguage.German), DesignTokens.For(InterfaceDensity.Compact), System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        var box = fields.Number("chart.point.explosion", () => { });
        box.IsEnabled = false;
        var window = new Window { Width = 200, Height = 200, Content = new StackPanel { Width = 40, Children = { box } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var placeholder = box.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "PART_Placeholder");
        Assert.Equal(TextTrimming.CharacterEllipsis, placeholder.TextTrimming);
        Assert.Equal(box.PlaceholderText, ToolTip.GetTip(box));
        window.Close();
    }, CancellationToken.None);
}
