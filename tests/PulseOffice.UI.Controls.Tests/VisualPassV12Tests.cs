using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class VisualPassV12Tests
{
    private static readonly string[] LargeCommands =
    [
        "folio.insert.pageBreak", "folio.insert.columnBreak", "folio.insert.tableOfContents", "folio.insert.indexEntry",
        "folio.insert.bibliographyEntry", "folio.tools.bibliography", "folio.object.properties", "folio.page.borders",
        "folio.spelling.check", "folio.macro.editor", "folio.table.textToTable", "folio.insert.media", "folio.changes.manage",
        "folio.tools.updateAll", "ledger.insert.table", "ledger.clipboard.paste", "ledger.macro.editor", "deck.slide.add",
        "deck.insert.table", "deck.macro.editor",
    ];

    private static DesignTokens.Metrics Metrics => DesignTokens.For(InterfaceDensity.Compact);

    private static Window Shown(Control content, double width = 400, double height = 300)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static double Left(Visual control, Window window) => control.TranslatePoint(default, window)!.Value.X;

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public Task No_large_ribbon_label_breaks_inside_a_word(UiLanguage language) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(language);
        var panel = new WrapPanel();
        foreach (var command in LargeCommands)
            foreach (var uniform in new[] { true, false })
                panel.Children.Add(new RibbonLargeLabel(texts[$"command.{command}.title"], Metrics.FontSize, uniform));
        var window = Shown(panel, 1200);

        Assert.All(panel.Children.OfType<RibbonLargeLabel>(), label =>
        {
            var lines = label.TextLayout.TextLines;
            Assert.InRange(lines.Count, 1, 2);
            foreach (var line in lines.Take(lines.Count - 1))
            {
                var end = line.FirstTextSourceIndex + line.Length;
                Assert.True(char.IsWhiteSpace(label.Text![end - 1]) || label.Text[end - 1] is '-' or '/', label.Text);
            }
        });
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Every_button_has_one_font_size() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var plain = new Button { Content = "Plain" };
        var primary = new Button { Content = "Primary", Classes = { "dialogPrimary" } };
        var quiet = new Button { Content = "Quiet", Classes = { "dialogQuiet" } };
        var toggle = new ToggleButton { Content = "Toggle" };
        var list = new ListBox { ItemsSource = new[] { "Row" } };
        var window = Shown(new StackPanel { Children = { plain, primary, quiet, toggle, list } });

        Assert.All(new Control[] { plain, primary, quiet, toggle, list.ContainerFromIndex(0)! },
            control => Assert.Equal(Metrics.FontSize, control.GetValue(TemplatedControl.FontSizeProperty)));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_focused_check_box_draws_the_accent_ring_outside_its_text() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var check = new CheckBox { Content = "Number the lines" };
        var window = Shown(new Border { Padding = new Thickness(20), Child = check });

        check.Focus(Avalonia.Input.NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();

        var ring = Assert.Single(AdornerLayer.GetAdornerLayer(check)!.Children.OfType<Border>());
        Assert.Null(ring.Child);
        Assert.True(ring.Margin.Left < 0 && ring.Margin.Right < 0);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Check_boxes_share_the_editor_column_and_start_at_the_edge_without_labels() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var alone = new FormPromptView(string.Empty, [new CheckField("a", "Alone")], texts);
        var mixed = new FormPromptView(string.Empty, [new TextField("name", "A name"), new CheckField("b", "Beside")], texts);
        var window = Shown(new StackPanel { Children = { alone, mixed } }, 600);

        Assert.Equal(Left(alone, window), Left(alone.GetVisualDescendants().OfType<CheckBox>().Single(), window), 1);
        Assert.Equal(
            Left(mixed.GetVisualDescendants().OfType<TextBox>().Single(), window),
            Left(mixed.GetVisualDescendants().OfType<CheckBox>().Single(), window), 1);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_section_whose_rows_are_all_hidden_hides_its_caption() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var form = new FormPromptView(string.Empty,
            [new CheckField("on", "On") { Section = "Main" }, new CheckField("more", "More") { Section = "Options", ShownWhen = values => values["on"] is true }],
            new TextCatalog(UiLanguage.English));
        var window = Shown(form);
        var options = form.Layout.Sections.Single(section => section.Title == "Options");

        Assert.False(options.IsVisible);
        form.GetVisualDescendants().OfType<CheckBox>().First().IsChecked = true;
        Assert.True(options.IsVisible);
        window.Close();
    }, CancellationToken.None);

    [Theory]
    [InlineData(3, 400, 1)]
    [InlineData(3, 170, 3)]
    [InlineData(4, 170, 2)]
    public Task Segments_share_one_row_or_wrap_in_even_rows(int count, double width, int rows) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var panel = new SegmentPanel();
        for (var index = 0; index < count; index++) panel.Children.Add(new Border { Width = 80, Height = 20 });
        panel.Measure(new Size(width, double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));

        Assert.Equal(rows, panel.Children.Select(child => child.Bounds.Y).Distinct().Count());
    }, CancellationToken.None);

    [Fact]
    public void An_explanation_is_never_cut_at_a_colon()
    {
        var text = "The caption numbers itself by category: Figures and tables count apart from each other. Change the category to restart the count from one.";
        var help = new HelpTextSplitter().Split(text);

        Assert.Equal("The caption numbers itself by category: Figures and tables count apart from each other.", help.Summary);
    }

    [Fact]
    public void Centimetres_are_shown_with_two_decimals()
    {
        var entry = new MeasureEntry(new MeasureOptions("cm", 0, 100, 0.05), new MeasureUnits(), System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("1.25", entry.Format(1.251));
        Assert.Equal("0.5", entry.Format(0.499));
    }

    [Fact]
    public Task A_choice_list_shows_every_option_whole() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var built = new ChoiceListField("issue", "Issues", ["One", "Two"], 1).Create(new TextCatalog(UiLanguage.English), Metrics);
        var window = Shown(built.Editor);

        Assert.Equal(1, built.Read());
        Assert.All(built.Editor.GetVisualDescendants().OfType<ListBoxItem>(), item => Assert.Equal(TextWrapping.Wrap, ((TextBlock)item.Content!).TextWrapping));
        window.Close();
    }, CancellationToken.None);
}
