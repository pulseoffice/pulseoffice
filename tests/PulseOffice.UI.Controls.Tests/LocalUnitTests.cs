using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class LocalUnitTests
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private static MeasureEntry Entry(string language, string culture, string unit) =>
        new(new MeasureOptions(unit, 0, 100, 0.1), new MeasureUnits(new TextCatalog(UiLanguage.Of(language))), CultureInfo.GetCultureInfo(culture));

    [Theory]
    [InlineData("ru", "cm", "см")]
    [InlineData("he", "mm", "מ״מ")]
    [InlineData("zh-Hans", "pt", "磅")]
    [InlineData("it", "cm", "cm")]
    [InlineData("ru", "%", "%")]
    public void A_unit_is_written_as_the_language_writes_it(string language, string unit, string shown) =>
        Assert.Equal(shown, Entry(language, "en-US", unit).DisplayLabel);

    [Theory]
    [InlineData("ru", "cm", "2 см", 2)]
    [InlineData("ru", "cm", "2 cm", 2)]
    [InlineData("ru", "cm", "20 мм", 2)]
    [InlineData("he", "mm", "5 מ\"מ", 5)]
    [InlineData("th", "cm", "3 ซม", 3)]
    [InlineData("tr", "%", "%50", 50)]
    [InlineData("tr", "%", "50 %", 50)]
    [InlineData("sw", "cm", "cm 4", 4)]
    public void Both_forms_of_a_unit_are_read(string language, string unit, string typed, double value) =>
        Assert.Equal(new MeasureParse(MeasureParseOutcome.Accepted, value), Entry(language, "en-US", unit).Parse(typed));

    [Theory]
    [InlineData("2 кг")]
    [InlineData("cm 2 cm")]
    [InlineData("cm")]
    public void Another_word_is_no_measure(string typed) =>
        Assert.Equal(MeasureParseOutcome.Invalid, Entry("ru", "ru-RU", "cm").Parse(typed).Outcome);

    [Fact]
    public void A_percentage_with_its_sign_follows_the_order_of_the_language()
    {
        Assert.Equal("%50", Entry("tr", "tr-TR", "%").FormatWithUnit(50));
        Assert.Equal("50%", Entry("en", "en-US", "%").FormatWithUnit(50));
    }

    [Theory]
    [InlineData("lines")]
    [InlineData("characters")]
    public void A_unit_named_by_the_caller_keeps_its_name(string name) => Assert.Equal(name, Entry("en", "en-US", name).DisplayLabel);

    [Fact]
    public void A_label_that_ends_with_a_local_unit_gives_the_unit() =>
        Assert.Equal(new LabelledUnit("Поле", "mm"), new MeasureLabelReader(new MeasureUnits(new TextCatalog(UiLanguage.Of("ru")))).Read("Поле (мм)"));

    [Fact]
    public Task A_number_box_reads_its_unit_in_both_forms() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var units = new MeasureUnits(new TextCatalog(UiLanguage.Of("ru")));
        var box = new NumberBox(new NumberEntry(new NumericBounds(0, 100), false, Russian), 1, units.Caption("pt"));
        var window = new Window { Content = box };
        window.Show();
        var field = box.GetVisualDescendants().OfType<TextBox>().Single();

        Assert.Contains(box.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "пт");
        field.Text = "2,5 пт";
        Assert.Equal(2.5, box.Read());
        field.Text = "3 pt";
        Assert.Equal(3, box.Read());
        field.Text = "4 см";
        Assert.Equal(3, box.Read());
        window.Close();
    }, CancellationToken.None);

    [Theory]
    [InlineData("tr-TR", "%100")]
    [InlineData("eu-ES", "% 100")]
    [InlineData("en-US", "100%")]
    public Task The_ribbon_zoom_box_writes_and_reads_the_percentage_as_the_language(string culture, string shown) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            var command = new CommandDefinition { Id = new CommandId("test.zoom"), RibbonControl = new NumberBoxSpec(() => 100, [100], 10, 400) { Unit = "%" }, Execute = (_, _) => Task.CompletedTask };
            var services = new RibbonServices(new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(), new RibbonSlotCatalog([new NumberBoxSlotFactory()]));
            var invocations = new List<RibbonInvocation>();
            var slot = new NumberBoxSlot(new RibbonItem(command, true, "Zoom", null), RibbonForm.Full, new RibbonBuildContext(services, invocations.Add));
            var box = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(slot).OfType<TextBox>().Single();
            Assert.Equal(shown, box.Text!.Replace('\u00A0', ' '));

            foreach (var typed in new[] { "%150", "150 %", "150" })
            {
                box.Text = typed;
                box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            }

            Assert.Equal([150d, 150d, 150d], invocations.Select(invocation => Assert.IsType<double>(invocation.Argument)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }, CancellationToken.None);
}
