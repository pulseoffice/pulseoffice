using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Ribbon;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class WrappedLabelTests
{
    [Theory]
    [InlineData("가나 다라마바사", 40, "가나 |다라마바사")]
    [InlineData("Vstavi predmete …", 60, "Vstavi |predmete …")]
    [InlineData("ตัวอักษรขนาดใหญ่", 30, "ตัวอักษรขนาดใหญ่")]
    [InlineData("Predmet …", 10, "Predmet …")]
    public Task A_large_ribbon_label_breaks_only_between_words(string title, double usual, string lines) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var label = new RibbonLargeLabel(title, 12, uniform: false, usualWidth: usual);
        label.Measure(Size.Infinity);
        var starts = label.TextLayout.TextLines.Skip(1).Select(line => line.FirstTextSourceIndex).Prepend(0).Append(title.Length).ToList();

        Assert.Equal(lines, string.Join('|', starts.Zip(starts.Skip(1), (from, to) => title[from..to])));
        Assert.Equal(title, label.Text);
    }, CancellationToken.None);

    [Theory]
    [InlineData("글머리 기호 및 번호 매기기", 100, "글머리 기호 및 |번호 매기기")]
    [InlineData("模板与样式管理器", 60, "模板与样式|管理器")]
    public Task A_fitted_label_breaks_between_words(string title, double room, string lines) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var label = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Words(title);
        label.FontSize = 12;
        label.Measure(new Size(room, double.PositiveInfinity));
        var starts = label.TextLayout.TextLines.Skip(1).Select(line => line.FirstTextSourceIndex).Prepend(0).Append(title.Length).ToList();

        Assert.Equal(lines, string.Join('|', starts.Zip(starts.Skip(1), (from, to) => title[from..to])));
        Assert.Equal(title, label.Text);
    }, CancellationToken.None);

    [Fact]
    public Task A_dialog_makes_room_for_the_longest_option_beside_a_long_label() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        const string longest = "Само пополнување формулари";
        var form = new FormPromptView("", [new ChoiceField("restriction", "Дозволи", ["Да", longest]), new TextField("password", "Лозинка (празно за без лозинка)")], new TextCatalog(UiLanguage.English));
        var window = new Window { Width = form.SuggestedWidth, Height = 300, Content = new Border { Padding = new Thickness(DialogLayoutMeasures.ChromeAllowance / 2, 0), Child = form } };
        window.Show();
        window.UpdateLayout();
        var text = new TextBlock { Text = longest, FontSize = 12 };
        text.Measure(Size.Infinity);

        Assert.InRange(form.GetVisualDescendants().OfType<ComboBox>().Single().Bounds.Width, text.DesiredSize.Width + 40, form.SuggestedWidth);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_label_that_wraps_reserves_its_whole_column() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var row = new DialogRow("Лозинка (празно за сосема без никаква лозинка)", new TextBox());

        Assert.Equal(DialogLayoutMeasures.LabelMaxWidth, row.LabelWidth, 0.5);
        Assert.True(new DialogRow("Дозволи", new TextBox()).LabelWidth < DialogLayoutMeasures.LabelMaxWidth / 2);
    }, CancellationToken.None);

    [Fact]
    public Task A_label_on_two_lines_does_not_stretch_its_field() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new VersionsView([], new TextCatalog(UiLanguage.Of("fil")));
        var window = new Window { Width = 560, Height = 400, Content = view };
        window.Show();
        window.UpdateLayout();
        var row = view.GetVisualDescendants().OfType<DialogRow>().First(row => row.Label is not null);

        Assert.True(row.Label!.TextLayout.TextLines.Count > 1);
        Assert.True(row.Editor.Bounds.Height < row.Bounds.Height);
        window.Close();
    }, CancellationToken.None);
}
