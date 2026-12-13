using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class VisualPassV11Tests
{
    private static DesignTokens.Metrics Metrics => DesignTokens.For(InterfaceDensity.Compact);

    private static Window Shown(Control content, double width = 400, double height = 300)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Theory]
    [InlineData(PaletteVariant.Light)]
    [InlineData(PaletteVariant.Dark)]
    public void The_outline_of_a_switch_that_is_off_is_visible(PaletteVariant variant)
    {
        var colours = Palette.Colors(variant);
        var contrast = new WcagColorContrast();

        Assert.True(contrast.Ratio(colours[Palette.Keys.FieldBorder], colours[Palette.Keys.SurfaceRaised]) >= 3);
    }

    [Fact]
    public Task A_dialog_scroller_keeps_its_bar_beside_the_fields() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var scroller = new DialogScroller(new Border { Height = 900 }) { Height = 200 };
        var window = Shown(scroller);

        var presenter = scroller.GetVisualDescendants().OfType<ScrollContentPresenter>().First();
        var bar = scroller.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().First(entry => entry.Orientation == Avalonia.Layout.Orientation.Vertical);

        Assert.True(presenter.Bounds.Right <= bar.Bounds.X + 0.5, $"{presenter.Bounds} / {bar.Bounds}");
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task The_primary_action_is_always_the_last_button() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var footer = new DialogFooter()
            .WithCancel("Cancel", () => { })
            .WithAction("Save", () => { }, primary: true)
            .WithAction("Don't save", () => { });
        var window = Shown(footer);

        Assert.Equal(["Cancel", "Don't save", "Save"], footer.GetVisualDescendants().OfType<Button>()
            .OrderBy(button => button.TranslatePoint(default, window)!.Value.X).Select(button => button.Content as string));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Number_and_measure_fields_share_one_spinner() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var number = new NumberBox(new NumberEntry(new NumericBounds(0, 10), true, culture), 1, Metrics);
        var measure = new MeasureField(new MeasureEntry(new MeasureOptions("cm", 0, 10, 1), new MeasureUnits(), culture), 1, new TextCatalog(UiLanguage.English), Metrics);
        var window = Shown(new StackPanel { Children = { number, measure } });

        Assert.Single(number.GetVisualDescendants().OfType<StepButtons>());
        Assert.Single(measure.GetVisualDescendants().OfType<StepButtons>());
        Assert.All(window.GetVisualDescendants().OfType<StepButtons>(), steps => Assert.Equal(2, steps.GetVisualDescendants().OfType<IconView>().Count()));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void The_gallery_offers_drawings_with_readable_names_and_no_command_icons()
    {
        var source = new BuiltInAssetSource(new IconCatalog(), new ShapeGeometry(), new ShapePathWriter(), new ShapePresets(), new TextCatalog(UiLanguage.Italian));

        var icons = source.Items(BuiltInAssetSource.IconsPackId);
        var shapes = source.Items(BuiltInAssetSource.ShapesPackId);

        Assert.Contains(icons, item => item.Name == "Cartella");
        Assert.All(icons.Concat(shapes), item => Assert.DoesNotMatch("ledger|folio|deck|shell|^asset|^shape|[.]", item.Name));
        Assert.Equal(source.Packs.Single(pack => pack.Id == BuiltInAssetSource.IconsPackId).ItemCount, icons.Count);
    }

    [Fact]
    public void A_path_breaks_after_its_separators_and_never_after_the_drive()
    {
        Assert.Equal("C:\u2060\\\u200BUsers\\\u200Bpt", WrappablePath.Of(@"C:\Users\pt"));
    }
}
