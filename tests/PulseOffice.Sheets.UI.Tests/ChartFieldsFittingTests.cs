using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class ChartFieldsFittingTests
{
    private static readonly PulseOffice.Testing.UiThreadSession Session = PulseOffice.Testing.UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task Narrow_chart_fields_wrap_at_words_and_trim_choices_with_a_tip() => Session.Dispatch(() =>
    {
        var fields = new ChartEditorFields(new TextCatalog(UiLanguage.German), DesignTokens.For(InterfaceDensity.Compact), System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        var check = fields.Check("chart.labels.category", () => { });
        var label = fields.Label("chart.point.explosion");
        var choice = fields.Choice("chart.series.dash", ["chart.dash.solid"], () => { });
        choice.SelectedIndex = 0;
        var window = new Window { Width = 200, Height = 400, Content = new StackPanel { Width = 60, Children = { check, choice, new StackPanel { Width = 110, Children = { label } } } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var caption = Assert.IsAssignableFrom<TextBlock>(check.Content);
        Assert.Equal(TextTrimming.CharacterEllipsis, caption.TextTrimming);
        Assert.Equal(caption.Text, ToolTip.GetTip(caption));
        Assert.Single(caption.TextLayout.TextLines);
        Assert.All(label.TextLayout.TextLines.Skip(1), line => Assert.True(char.IsWhiteSpace(label.Text![line.FirstTextSourceIndex - 1])));
        Assert.NotNull(choice.ItemTemplate);
        var pair = fields.Pair(new Border(), new Border());
        Assert.All(((Grid)pair).Children, child => Assert.Equal(Avalonia.Layout.VerticalAlignment.Bottom, child.VerticalAlignment));
        window.Close();
    }, CancellationToken.None);
}
